using UnityEngine;

namespace Strike3D
{
    /// <summary>
    /// The bundled scene is intentionally empty; this hook creates the whole game
    /// (arena, player, UI, audio and simulation) when any scene starts playing.
    /// </summary>
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (GameManager.Instance != null) return;
            if (Object.FindObjectOfType<GameManager>() != null) return;
            var go = new GameObject("Strike 3D Game");
            go.AddComponent<GameManager>();
        }
    }
}
