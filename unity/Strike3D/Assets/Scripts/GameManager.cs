using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Strike3D
{
    public enum GameState { Ready, Playing, Paused, Over }

    /// <summary>
    /// Owns the whole Strike 3D simulation: builds the arena and player rig at runtime,
    /// drives wave spawning, drops, scoring and the ready / paused / game-over flow.
    /// Wave formulas and combat tuning follow the original browser game.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        const string BestScoreKey = "Strike3D.BestScore";
        const float FlowRebuildInterval = 0.25f;
        const float WaveClearDelay = 1.8f;
        const float DropChance = 0.45f;

        public GameState State { get; private set; } = GameState.Ready;
        public PlayerController Player { get; private set; }
        public HudController Hud { get; private set; }
        public FlowField Flow { get; private set; }
        public List<Enemy> Enemies { get; } = new List<Enemy>();
        public List<Pickup> Pickups { get; } = new List<Pickup>();

        public Transform ActorRoot { get; private set; }
        public Transform PickupRoot { get; private set; }
        public Transform ProjectileRoot { get; private set; }

        public int Wave { get; private set; }
        public int Score { get; private set; }
        public int BestScore { get; private set; }
        public bool NewBest { get; private set; }
        public float WaveDelay { get; private set; }

        /// <summary>Frame on which the cursor was most recently captured.</summary>
        public int CursorLockedFrame { get; private set; } = -10;

        public int EnemiesRemaining
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Enemies.Count; i++)
                {
                    Enemy e = Enemies[i];
                    if (e != null && !e.IsDead) count++;
                }
                return count;
            }
        }

        public int Hostiles => EnemiesRemaining;

        int flowCellX = int.MinValue;
        int flowCellZ = int.MinValue;
        float flowTimer;
        int bestAtRunStart;
        bool bestDirty;

        // ------------------------------------------------------------------ lifecycle
        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // Enemies should never block the player's CharacterController physically;
            // they are still hit by weapon raycasts and AI uses the grid for line of sight.
            Physics.IgnoreLayerCollision(Enemy.Layer, 11, true);

            // Recover from a previous paused state when domain reload is disabled.
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            BestScore = Mathf.Max(0, PlayerPrefs.GetInt(BestScoreKey, 0));

            MaterialLibrary.Init();

            PostFxAndEnvironment.ConfigureEnvironment(transform);
            ArenaBuilder.Build(transform);

            ActorRoot = new GameObject("Actors").transform;
            ActorRoot.SetParent(transform, false);
            PickupRoot = new GameObject("Pickups").transform;
            PickupRoot.SetParent(transform, false);
            ProjectileRoot = new GameObject("Projectiles").transform;
            ProjectileRoot.SetParent(transform, false);

            Flow = new FlowField();

            EffectsManager.Create(transform);
            GameAudio.Create(transform);

            Player = PlayerController.Create(transform);

            PostFxAndEnvironment.CreateGlobalVolume(transform);

            Hud = HudController.Create(transform, this);

            // The run starts on the title overlay.
            ClearDynamicObjects();
            ResetRunState();
            if (Player != null)
            {
                Player.ResetPlayer();
                Player.InputEnabled = false;
            }
            RebuildFlow();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (Hud != null) Hud.OnStateChanged();
            if (GameAudio.Instance != null) GameAudio.Instance.SetMenuDuck(true);
        }

        void OnDestroy()
        {
            PersistBest();
            if (Instance == this)
            {
                Instance = null;
                Time.timeScale = 1f;
                AudioListener.pause = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        void OnApplicationQuit()
        {
            PersistBest();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) PersistBest();
        }

#if !UNITY_EDITOR
        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && State == GameState.Playing) Pause();
        }
#endif

        // ------------------------------------------------------------------ input / flow
        void Update()
        {
            HandleGlobalInput();
            if (State != GameState.Playing) return;

            float dt = Time.deltaTime;
            if (WaveDelay > 0f)
            {
                WaveDelay -= dt;
                if (WaveDelay <= 0f)
                {
                    WaveDelay = 0f;
                    NextWave();
                }
            }

            UpdateFlow(dt);

            // Prune destroyed references (normally removed eagerly in the callbacks).
            for (int i = Enemies.Count - 1; i >= 0; i--)
                if (Enemies[i] == null) Enemies.RemoveAt(i);
            for (int i = Pickups.Count - 1; i >= 0; i--)
                if (Pickups[i] == null) Pickups.RemoveAt(i);

            // Clicking the arena while playing recaptures the mouse.
            if (Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0))
                RequestCursorLock();
        }

        void HandleGlobalInput()
        {
            if (Input.GetKeyDown(KeyCode.R))
            {
                StartRun();
                return;
            }

            if (Input.GetKeyDown(KeyCode.P))
            {
                if (State == GameState.Playing) Pause();
                else if (State == GameState.Paused) Resume();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (State == GameState.Playing) Pause();
                else if (State == GameState.Paused) ReturnToMenu();
                return;
            }

            bool confirm = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space);
            if (confirm)
            {
                if (State == GameState.Ready || State == GameState.Over)
                {
                    StartRun();
                    return;
                }
                if (State == GameState.Paused)
                {
                    Resume();
                    return;
                }
            }
        }

        void UpdateFlow(float dt)
        {
            if (Player == null) return;
            flowTimer -= dt;
            Vector2Int cell = MapData.WorldToCellInt(Player.transform.position);
            if (flowTimer <= 0f || cell.x != flowCellX || cell.y != flowCellZ)
            {
                RebuildFlow();
                flowTimer = FlowRebuildInterval;
            }
        }

        void RebuildFlow()
        {
            if (Flow == null || Player == null) return;
            Vector2Int cell = MapData.WorldToCellInt(Player.transform.position);
            Flow.Rebuild(cell);
            flowCellX = cell.x;
            flowCellZ = cell.y;
            flowTimer = FlowRebuildInterval;
        }

        // ------------------------------------------------------------------ state transitions
        /// <summary>Click / Space / Enter action on the overlays.</summary>
        public void PrimaryAction()
        {
            if (State == GameState.Ready || State == GameState.Over) StartRun();
            else if (State == GameState.Paused) Resume();
        }

        public void TogglePause()
        {
            if (State == GameState.Playing) Pause();
            else if (State == GameState.Paused) Resume();
        }

        public void Pause()
        {
            if (State != GameState.Playing) return;
            State = GameState.Paused;
            PersistBest();
            Time.timeScale = 0f;
            if (GameAudio.Instance != null) GameAudio.Instance.SetListenerPaused(true);
            ReleaseCursor();
            ClearUiSelection();
            if (Hud != null) Hud.OnStateChanged();
        }

        public void Resume()
        {
            if (State != GameState.Paused) return;
            State = GameState.Playing;
            Time.timeScale = 1f;
            if (GameAudio.Instance != null)
            {
                GameAudio.Instance.SetListenerPaused(false);
                GameAudio.Instance.SetMenuDuck(false);
            }
            RequestCursorLock();
            ClearUiSelection();
            if (Hud != null) Hud.OnStateChanged();
        }

        /// <summary>Starts a fresh run from Ready / Over / Paused.</summary>
        public void StartRun()
        {
            Time.timeScale = 1f;
            if (GameAudio.Instance != null)
            {
                GameAudio.Instance.SetListenerPaused(false);
                GameAudio.Instance.SetMenuDuck(false);
            }

            ClearDynamicObjects();
            ResetRunState();
            bestAtRunStart = BestScore;

            if (Player != null)
            {
                Player.ResetPlayer();
                Player.InputEnabled = true;
            }

            State = GameState.Playing;
            RequestCursorLock();
            ClearUiSelection();

            RebuildFlow();
            if (Hud != null) Hud.OnStateChanged();
            NextWave();
        }

        public void RestartRun()
        {
            StartRun();
        }

        public void ReturnToMenu()
        {
            Time.timeScale = 1f;
            if (GameAudio.Instance != null)
            {
                GameAudio.Instance.SetListenerPaused(false);
                GameAudio.Instance.SetMenuDuck(true);
            }

            PersistBest();
            ClearDynamicObjects();
            ResetRunState();

            if (Player != null)
            {
                Player.ResetPlayer();
                Player.InputEnabled = false;
            }

            State = GameState.Ready;
            ReleaseCursor();
            ClearUiSelection();
            RebuildFlow();
            if (Hud != null) Hud.OnStateChanged();
        }

        void ResetRunState()
        {
            Wave = 0;
            Score = 0;
            WaveDelay = 0f;
            NewBest = false;
            flowTimer = 0f;
            flowCellX = int.MinValue;
            flowCellZ = int.MinValue;
            Enemies.Clear();
            Pickups.Clear();
        }

        void ClearDynamicObjects()
        {
            DestroyChildren(ActorRoot);
            DestroyChildren(PickupRoot);
            DestroyChildren(ProjectileRoot);
            Enemies.Clear();
            Pickups.Clear();
        }

        static void DestroyChildren(Transform root)
        {
            if (root == null) return;
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                GameObject child = root.GetChild(i).gameObject;
                // Deactivate first so old actors stop updating and damaging the player
                // during the remainder of this frame; Destroy itself is deferred.
                child.SetActive(false);
                Destroy(child);
            }
        }

        public void RequestCursorLock()
        {
            if (State != GameState.Playing) return;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            CursorLockedFrame = Time.frameCount;
        }

        void ReleaseCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        static void ClearUiSelection()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        // ------------------------------------------------------------------ waves / combat
        void NextWave()
        {
            Wave++;
            int grunts = Mathf.Min(8, 3 + Wave);
            int brutes = Mathf.Max(0, Mathf.Min(3, Mathf.FloorToInt((Wave - 1) / 2f)));

            for (int i = 0; i < grunts; i++)
            {
                Vector3 spot = RandomFloorSpot(5f);
                Enemy e = Enemy.Spawn(EnemyKind.Grunt, spot, Wave, ActorRoot);
                if (e != null) Enemies.Add(e);
            }
            for (int i = 0; i < brutes; i++)
            {
                Vector3 spot = RandomFloorSpot(6f);
                Enemy e = Enemy.Spawn(EnemyKind.Brute, spot, Wave, ActorRoot);
                if (e != null) Enemies.Add(e);
            }

            SpawnPickup(PickupType.Health, RandomFloorSpot(3f));
            SpawnPickup(PickupType.Ammo, RandomFloorSpot(3f));

            RebuildFlow();

            if (Hud != null)
            {
                string banner = "WAVE " + Wave + (brutes > 0 ? "  ·  BRUTE INBOUND" : "  ·  HOSTILES INBOUND");
                Hud.ShowBanner(banner, 2.1f);
            }
            if (GameAudio.Instance != null) GameAudio.Instance.Play(Sfx.WaveStart, 0.8f, 1f, 0.02f);
        }

        void WaveCleared()
        {
            WaveDelay = WaveClearDelay;
            int bonus = 100 + Wave * 50;
            AddScore(bonus);

            if (Player != null) Player.Heal(8f);

            if (Hud != null)
            {
                Hud.ShowBanner("WAVE " + Wave + " CLEARED  ·  +" + bonus, 1.8f);
            }
            if (GameAudio.Instance != null) GameAudio.Instance.Play(Sfx.WaveClear, 0.85f, 1f, 0.02f);
        }

        public void OnEnemyKilled(Enemy enemy, Vector3 center)
        {
            if (enemy != null) Enemies.Remove(enemy);
            if (State != GameState.Playing) return;

            if (enemy != null)
            {
                AddScore(enemy.ScoreValue);

                if (Random.value < DropChance && Player != null)
                {
                    bool needHealth = Player.Health < 70f;
                    bool needAmmo = Player.Weapon != null && Player.Weapon.AmmoAmount < WeaponController.MaxAmmo - 8f;
                    PickupType type = Random.value < (needHealth ? 0.6f : 0.35f) ? PickupType.Health : PickupType.Ammo;
                    if (type == PickupType.Ammo && !needAmmo) type = PickupType.Health;
                    if (type == PickupType.Health && !needHealth && Random.value < 0.5f) type = PickupType.Ammo;
                    SpawnPickup(type, enemy.transform.position);
                }
            }

            if (EnemiesRemaining == 0 && WaveDelay <= 0f) WaveCleared();
        }

        public void NotifyEnemyHit(bool killed)
        {
            if (Hud != null) Hud.ShowHitMarker(killed);
        }

        public void OnPlayerDied()
        {
            if (State != GameState.Playing) return;
            State = GameState.Over;
            if (Player != null) Player.InputEnabled = false;
            NewBest = Score > bestAtRunStart && Score > 0;
            PersistBest();
            ReleaseCursor();
            ClearUiSelection();
            if (GameAudio.Instance != null)
            {
                GameAudio.Instance.SetListenerPaused(false);
                GameAudio.Instance.Play(Sfx.GameOver, 0.9f, 1f, 0.02f);
            }
            if (Hud != null) Hud.OnStateChanged();
        }

        public void ShowNotice(string text, Color color, float duration = 1.4f)
        {
            if (Hud != null) Hud.ShowNotice(text, color, duration);
        }

        public void RemovePickup(Pickup pickup)
        {
            if (pickup != null) Pickups.Remove(pickup);
        }

        Pickup SpawnPickup(PickupType type, Vector3 worldPos)
        {
            Pickup p = Pickup.Spawn(type, new Vector3(worldPos.x, 0f, worldPos.z), PickupRoot);
            if (p != null) Pickups.Add(p);
            return p;
        }

        void AddScore(int points)
        {
            Score += points;
            if (Score > BestScore)
            {
                BestScore = Score;
                bestDirty = true;
            }
        }

        void PersistBest()
        {
            if (!bestDirty) return;
            bestDirty = false;
            PlayerPrefs.SetInt(BestScoreKey, BestScore);
            PlayerPrefs.Save();
        }

        // ------------------------------------------------------------------ spawn helpers
        Vector3 RandomFloorSpot(float minPlayerDistanceCells)
        {
            Vector2 playerCell = Player != null ? MapData.WorldToCell(Player.transform.position) : new Vector2(MapData.StartCell.x + 0.5f, MapData.StartCell.y + 0.5f);

            for (int tries = 0; tries < 200; tries++)
            {
                Vector2Int cell = MapData.FloorCells[Random.Range(0, MapData.FloorCells.Count)];
                float x = cell.x + 0.5f + (Random.value - 0.5f) * 0.36f;
                float z = cell.y + 0.5f + (Random.value - 0.5f) * 0.36f;
                Vector2 p = new Vector2(x, z);

                if (Vector2.Distance(p, playerCell) < minPlayerDistanceCells) continue;
                if (!MapData.CanOccupy(x, z, 0.3f)) continue;

                bool blocked = false;
                for (int i = 0; i < Enemies.Count; i++)
                {
                    Enemy e = Enemies[i];
                    if (e == null || e.IsDead) continue;
                    Vector2 ec = MapData.WorldToCell(e.transform.position);
                    if (Vector2.Distance(ec, p) < 0.8f)
                    {
                        blocked = true;
                        break;
                    }
                }
                if (blocked) continue;

                return MapData.CellToWorld(x, z, 0f);
            }

            Vector2Int fallback = MapData.FloorCells[Random.Range(0, MapData.FloorCells.Count)];
            return MapData.CellCenter(fallback.x, fallback.y, 0f);
        }
    }
}
