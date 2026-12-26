using UnityEngine;

namespace RumbleBibleStudy.Inscryption;

public class InscryptionMain
{
    public static void LoadAssets(AssetBundle bundle)
    {
        InscryptionAssetStorage.Load(bundle);
        CardRegistry.RegisterCards();
    }

    /// <summary>Spawns the table and board. Does nothing if that already happened.</summary>
    public static void Setup() => InscryptionMatch.Setup();
}
