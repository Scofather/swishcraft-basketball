using UnityEngine;

namespace SwishCraft
{
    /// <summary>
    /// Automatically builds the entire 3D basketball court, compound-collider hoop, ball,
    /// lighting, camera, and Arcade HUD the instant you press Play in ANY empty Unity scene!
    ///
    /// WHY THIS PATTERN WORKS SO WELL:
    /// Hand-authored Unity .unity YAML scene files often break across different Unity versions
    /// (e.g., Unity 2021 vs 2022 LTS vs Unity 6) due to internal GUID or render-pipeline changes.
    /// Using [RuntimeInitializeOnLoadMethod] guarantees zero missing-prefab errors!
    /// </summary>
    public static class SwishCraftBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBoot()
        {
            // If the user manually placed a SwishCraftGameManager in the scene, respect it.
            if (Object.FindObjectOfType<SwishCraftGameManager>() != null)
                return;

            GameObject root = new GameObject("SwishCraft_GameRoot");
            root.AddComponent<SwishCraftGameManager>();
        }
    }
}
