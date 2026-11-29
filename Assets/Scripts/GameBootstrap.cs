using UnityEngine;

namespace WW3D
{
    /// <summary>Creates the game in any scene when you press Play, so no scene setup is needed.</summary>
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Object.FindAnyObjectByType<CampaignManager>() != null) return;
            new GameObject("Campaign").AddComponent<CampaignManager>();
        }
    }
}
