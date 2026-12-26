using Il2CppExitGames.Client.Photon;
using Il2CppPhoton.Realtime;
using Il2CppRUMBLE.Interactions.InteractionBase;
using Il2CppRUMBLE.Players.Subsystems;
using Il2CppTMPro;
using MelonLoader;
using RumbleBibleStudy.Inscryption;
using RumbleModdingAPI.RMAPI;
using UnityEngine;
using BuildInfo = RumbleBibleStudy.BuildInfo;
using Player = Il2CppRUMBLE.Players.Player;

[assembly: MelonInfo(typeof(RumbleBibleStudy.Main), BuildInfo.ModName, BuildInfo.ModVersion, BuildInfo.Author)]
[assembly: MelonGame("Buckethead Entertainment", "RUMBLE")]
[assembly: MelonAdditionalDependencies("UIFramework")]

namespace RumbleBibleStudy;

public static class BuildInfo
{
    public const string ModName = "RumbleBibletudy";
    public const string ModVersion = "1.9";
    public const string Description = "Shoutout my boy Jeus H Christ";
    public const string Author = "oreotrollturbo";
    public const string Company = "";
}

public class Main : Utilities.RumbleMod
{
    public static CampfireSetupSmall campfireSetup;


    public static GameObject heavenIsh;


    public static Main Instance;
    const string AssetBundlePath = "RumbleBibleStudy.AssetBundles.biblestudy";

    private GameObject rumbleBible;

    public override void OnLateInitializeMelon()
    {
        Instance = this;
        BibleSettings.Init(this);
        Actions.onMapInitialized += SceneLoaded;
        Actions.onPlayerSpawned += (player) =>
        {
            BibleNetwork.OnPlayerSpawned(player);
            InscryptionMatch.Current?.OnPlayerSpawned(); // only does something on the host
        };
        
        //Actions.onPlayerSpawned += (player) => HatAdder.AddHat(player);
    }

    public void SendBibleEvent(string message)
    {
        var data = new List<Il2CppSystem.Object>();
        data.Add((Il2CppSystem.String)message);

        var options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
        RaiseEvent(data, options, SendOptions.SendReliable);
    }

    public override void OnEvent(List<Il2CppSystem.Object> data)
    {
        if (data == null || data.Count < 1) return;
        string message = data[0].ToString();
        if (InscryptionNet.HandleEvent(message)) return;
        BibleNetwork.HandleEvent(message);
    }
    
    private Transform GetRightHand(Player p) => p.Controller.gameObject.transform.GetChild(2).GetChild(2);

    private void SceneLoaded(string mapName)
    {
        TableInput.RightHand = GetRightHand(Calls.Players.GetLocalPlayer());
        
        if (mapName == "Gym" && campfireSetup.Root == null)
        {
            SetupBibleStudy();
            SetupBible();
            SetupFunnies();
        }

        // Nothing is set up yet (e.g. the first map loaded wasn't the Gym)
        if (campfireSetup.Root == null || campfireSetup.toggleVisible == null) return;

        bool isPark = mapName == "Park";
        if (isPark) Inscryption.InscryptionMain.Setup(); // first visit only
        Inscryption.InscryptionMatch.Current?.OnMapChanged(isPark); // null until the first Park visit
        //Inscryption.CardSpawnTest.OnMapChanged(isPark, campfireSetup.Root.transform);

        if (!isPark) BibleNetwork.DestroyAll();
        else BibleNetwork.RequestStateWithRetries();

        // Force the main toggle (and everything downstream of it) off whenever we're not on Park
        if (!isPark && campfireSetup.toggleVisible.isOn)
        {
            campfireSetup.toggleVisible.SetState(false);
        }

        bool bibleStudyActive = isPark && campfireSetup.toggleVisible.isOn;
        campfireSetup.Root.SetActive(bibleStudyActive);

        // Sub-buttons stay hidden until the main campfire setup is actually turned on
        campfireSetup.toggleSize.SetActive(bibleStudyActive);
        campfireSetup.toggleFire.SetActive(bibleStudyActive);
        campfireSetup.toggleCollision.SetActive(bibleStudyActive);
        campfireSetup.toggleMuteEveryone.SetActive(bibleStudyActive);
        campfireSetup.toggleBible.SetActive(bibleStudyActive);
        if (!bibleStudyActive) HideBible();
    }

    public void SetupBibleStudy()
    {
        BibleNetwork.Create();
        campfireSetup.Root = new GameObject();
        campfireSetup.Root.transform.position = new Vector3(0.3931f, -5.9f, 0.879f);
        campfireSetup.Root.transform.rotation = Quaternion.Euler(0, 332.4427f, 0);
        GameObject.DontDestroyOnLoad(campfireSetup.Root);
        campfireSetup.Root.name = "BibleStudy";
        LoadAssets();

        Light campfireLight = campfireSetup.campfire.AddComponent<Light>();
        campfireLight.type = LightType.Point;
        campfireLight.range = 200f;
        campfireLight.intensity = 10;
        campfireLight.color = new Color(0.851f, 0.604f, 0.059f, 1f);
        campfireLight.shadows = LightShadows.Soft;

        campfireSetup.barrel.transform.localPosition = new Vector3(-3.8836f, 0, -5.7655f);

        campfireSetup.lute.transform.localPosition = new Vector3(-3.2656f, 0f, -5.5491f);
        campfireSetup.lute.transform.rotation = Quaternion.Euler(345.9273f, 36.8949f, 0);

        campfireSetup.tent.transform.localPosition = new Vector3(-3.3328f, 0f, 10.3546f);
        campfireSetup.tent.transform.rotation = Quaternion.Euler(0f, 173.0179f, 0);

        campfireSetup.crate.transform.localPosition = new Vector3(-6.0746f, 0f, 6.1782f);

        campfireSetup.lantern.transform.localPosition = new Vector3(-5.9854f, 0.58f, 6.0763f);

        Action<bool> toggleButtonAction = (state) =>
        {
            campfireSetup.Root.SetActive(state);
            campfireSetup.toggleSize.SetActive(state);
            campfireSetup.toggleFire.SetActive(state);
            campfireSetup.toggleCollision.SetActive(state);
            campfireSetup.toggleMuteEveryone.SetActive(state);
            campfireSetup.toggleBible.SetActive(state);
            if (!state) HideBible();
        }; //8.0693 -4.7024 -1.7616
        ToggleButton toggleToggleButton = new ToggleButton(new Vector3(8.0693f, -4.4024f, -1.7616f),
            "Toggle Bible study mode", "BibleStudyToggle", (Transform)null, toggleButtonAction, false, true);
        toggleToggleButton.Rotate(Quaternion.Euler(90f, 292.3613f, 0));
        campfireSetup.toggleVisible = toggleToggleButton;

        // All sub-buttons below are children of the main toggle, so they inherit its rotation and size.

        Action<bool> toggleSizeButtonAction = (state) =>
        {
            Transform center = campfireSetup.campfire.transform;

            if (state)
            {
                // 2x2 Square layout (8 Benches)
                // Left Side (-3.9 on X)
                campfireSetup.bench1.transform.localPosition = new Vector3(-3.9f, 0, -1.75f);
                campfireSetup.bench5.transform.localPosition = new Vector3(-3.9f, 0, 1.75f);
                // Right Side (3.9 on X)
                campfireSetup.bench2.transform.localPosition = new Vector3(3.9f, 0, -1.75f);
                campfireSetup.bench6.transform.localPosition = new Vector3(3.9f, 0, 1.75f);
                // Back Side (-3.9 on Z)
                campfireSetup.bench3.transform.localPosition = new Vector3(-1.75f, 0, -3.9f);
                campfireSetup.bench7.transform.localPosition = new Vector3(1.75f, 0, -3.9f);
                // Front Side (3.9 on Z)
                campfireSetup.bench4.transform.localPosition = new Vector3(-1.75f, 0, 3.9f);
                campfireSetup.bench8.transform.localPosition = new Vector3(1.75f, 0, 3.9f);

                campfireSetup.bench5.SetActive(true);
                campfireSetup.bench6.SetActive(true);
                campfireSetup.bench7.SetActive(true);
                campfireSetup.bench8.SetActive(true);
            }
            else
            {
                campfireSetup.bench1.transform.localPosition = new Vector3(-3.9f, 0, 0);
                campfireSetup.bench2.transform.localPosition = new Vector3(3.9f, 0, 0);
                campfireSetup.bench3.transform.localPosition = new Vector3(0, 0, -3.9f);
                campfireSetup.bench4.transform.localPosition = new Vector3(0, 0, 3.9f);

                if (campfireSetup.bench5 != null)
                {
                    campfireSetup.bench5.SetActive(false);
                    campfireSetup.bench6.SetActive(false);
                    campfireSetup.bench7.SetActive(false);
                    campfireSetup.bench8.SetActive(false);
                }
            }

            campfireSetup.bench1.transform.LookAt(center);
            campfireSetup.bench2.transform.LookAt(center);
            campfireSetup.bench3.transform.LookAt(center);
            campfireSetup.bench4.transform.LookAt(center);

            if (campfireSetup.bench5 != null)
            {
                campfireSetup.bench5.transform.LookAt(center);
                campfireSetup.bench6.transform.LookAt(center);
                campfireSetup.bench7.transform.LookAt(center);
                campfireSetup.bench8.transform.LookAt(center);
            }
        };

        toggleSizeButtonAction(false);

        ToggleButton toggleSizeButton = new ToggleButton(new Vector3(-0.4f, 0f, 0.3f), "Toggle last supper",
            "BibleStudyMoreSeats", toggleToggleButton.button.transform, toggleSizeButtonAction, false, true);
        campfireSetup.toggleSize = toggleSizeButton;

        Action<bool> toggleFireAction = (state) =>
        {
            GameObject campfire = campfireSetup.campfire;
            campfire.GetComponent<Light>().enabled = state;

            campfire.transform.GetChild(0).gameObject.SetActive(state);
            campfire.transform.GetChild(1).gameObject.SetActive(state);
        };
        ToggleButton toggleFireButton = new ToggleButton(new Vector3(0.4f, 0f, 0.3f), "Toggle god's presence",
            "BibleStudyToggleFire", toggleToggleButton.button.transform, toggleFireAction, true, true);
        campfireSetup.toggleFire = toggleFireButton;

        Action<bool> muteEveryoneAction = (state) => { ToggleMuteEveryone(state); };
        ToggleButton toggleMuteEveryone = new ToggleButton(new Vector3(0.0f, 0.04f, 0.65f), "Toggle mute everyone",
            "BibleStudyToggleMuteAll", toggleToggleButton.button.transform, muteEveryoneAction, false, true);
        campfireSetup.toggleMuteEveryone = toggleMuteEveryone;

        Action<bool> toggleCollisionAction = (state) => { ToggleAllCollision(state); };

        ToggleButton toggleCollisionButton = new ToggleButton(new Vector3(0f, 0.05f, 0.3f), "Toggle collision",
            "BibleStudyToggleCollision", toggleToggleButton.button.transform, toggleCollisionAction, true, true);
        campfireSetup.toggleCollision = toggleCollisionButton;

        Action<bool> toggleBibleAction = (state) =>
        {
            if (state)
                BibleNetwork.SpawnLocal(RumbleBible.defaultBiblePosition,RumbleBible.defaultBibleRotation);
            else
                BibleNetwork.DestroyLocal();
        };
        ToggleButton toggleBibleButton = new ToggleButton(new Vector3(0.8f, 0f, 0.3f), "ToggleBible",
            "BibleStudyToggleBible", toggleToggleButton.button.transform, toggleBibleAction, false, true);
        campfireSetup.toggleBible = toggleBibleButton;

        RegisterEvents();
    }

    public void SetupFunnies()
    {
        Vector3 bookPosition = new(29.914f, -22.218f, -22.7625f);

        // There is no book once the confirmation file exists, but the crosses still need placing
        if (campfireSetup.EpicBook != null)
        {
            campfireSetup.EpicBook.transform.position = bookPosition;
            campfireSetup.EpicBook.transform.rotation = Quaternion.Euler(0f, 0f, 180f);
        }

        campfireSetup.EdensGateCross2.transform.position = new Vector3(-33.1071f, -24.2361f, -8.3127f);
        FaceTargetHorizontal(campfireSetup.EdensGateCross2.transform, bookPosition);
        campfireSetup.EdensGateCross2.transform.localScale *= 1.4f;

        campfireSetup.EdensGateCross1.transform.position = new Vector3(44.9231f, 11.1433f, 22.0645f);
        FaceTargetHorizontal(campfireSetup.EdensGateCross1.transform, campfireSetup.EdensGateCross2.transform.position);
        campfireSetup.EdensGateCross1.transform.localScale *= 1.4f;

        campfireSetup.EdensGateCross0.transform.position = new Vector3(4.6562f, -5.7201f, -8.3736f);
        FaceTargetHorizontal(campfireSetup.EdensGateCross0.transform, campfireSetup.EdensGateCross1.transform.position);
        campfireSetup.EdensGateCross0.transform.localScale *= 1.4f;
    }

    private static void FaceTargetHorizontal(Transform source, Vector3 target)
    {
        Vector3 direction = target - source.position;
        direction.y = 0f;

        if (direction.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        float yDiff = target.y - source.position.y;
        const float deadzone = 2.6f;

        float pitchX = 0f;
        if (yDiff > deadzone)
        {
            pitchX = -13f;
        }
        else if (yDiff < -deadzone)
        {
            pitchX = 10f;
        }

        Quaternion horizontalLook = Quaternion.LookRotation(direction);
        source.rotation = horizontalLook * Quaternion.Euler(pitchX, 0f, 0f);
    }

    public void SetupBible()
    {
        campfireSetup.bible.transform.localScale = new Vector3(7.7504f, 6.4154f, 6.4f);
        GameObject.DontDestroyOnLoad(campfireSetup.bible);
        campfireSetup.bible.SetActive(false); // must stay inactive, copies are cloned from it
        BibleNetwork.Template = campfireSetup.bible;

        SetupPagedBook();
    }

    private void SetupPagedBook()
    {
        if (File.Exists(PagedBook.ConfirmationFile)) return;

        GameObject copy = GameObject.Instantiate(campfireSetup.bible, campfireSetup.Root.transform);
        copy.name = "PagedBook";
        copy.transform.localPosition = new Vector3(-6.3f, 0.58f, 6.0f);
        copy.AddComponent<PagedBook>();
        copy.SetActive(true); // runs Awake (builds the buttons), then PagedBook hides itself until the crosses are seen

        campfireSetup.EpicBook = copy;

        // The book is inactive, so it can't watch the crosses itself; the root does it instead
        CrossWatcher watcher = campfireSetup.Root.AddComponent<CrossWatcher>();
        watcher.book = copy;
    }

    private void HideBible()
    {
        campfireSetup.toggleBible.SetState(false);
        BibleNetwork.DestroyLocal();
    }

    private AssetBundle bundle;
    private readonly Dictionary<string, GameObject> prefabCache = new();

    public void LoadAssets()
    {
        bundle = AssetBundles.LoadAssetBundleFromStream(this, AssetBundlePath);
        if (bundle == null)
        {
            MelonLogger.Error("Failed to load biblestudy bundle");
            return;
        }

        campfireSetup.campfire = SpawnAndParent("Campfire");

        campfireSetup.barrel = SpawnAndParent("Barrel");
        campfireSetup.lute = SpawnAndParent("Lute");
        campfireSetup.tent = SpawnAndParent("Tent");
        campfireSetup.lantern = SpawnAndParent("Lantern");
        campfireSetup.crate = SpawnAndParent("Crate");

        campfireSetup.bench1 = SpawnAndParent("Bench");
        campfireSetup.bench2 = SpawnAndParent("Bench");
        campfireSetup.bench3 = SpawnAndParent("Bench");
        campfireSetup.bench4 = SpawnAndParent("Bench");
        campfireSetup.bench5 = SpawnAndParent("Bench");
        campfireSetup.bench6 = SpawnAndParent("Bench");
        campfireSetup.bench7 = SpawnAndParent("Bench");
        campfireSetup.bench8 = SpawnAndParent("Bench");

        campfireSetup.bible = SpawnAndParent("InteractiveBible", false);

        campfireSetup.EdensGateCross0 = SpawnAndParent("FarCry5Cross");
        campfireSetup.EdensGateCross1 = SpawnAndParent("FarCry5Cross");
        campfireSetup.EdensGateCross2 = SpawnAndParent("FarCry5Cross");

        heavenIsh = SpawnAndParent("HeavenPrefab", false);
        GameObject.DontDestroyOnLoad(heavenIsh);
        heavenIsh.SetActive(false);
        heavenIsh.transform.position = new Vector3(1.2969f, -69.9586f, -26.8217f);

        // Hats are kept as raw prefab assets (not scene objects) so their authored
        // position/rotation/scale survive. Each player gets a fresh Instantiate of them.
        HatAdder.ElfHat = LoadRawPrefab("ElfHatPrefab");
        HatAdder.SantaHat = LoadRawPrefab("SantaHatPrefab");
        HatAdder.TopHat = LoadRawPrefab("TopHatPrefab");
        
        Inscryption.InscryptionMain.LoadAssets(bundle);

        bundle.Unload(false);
        bundle = null;
        prefabCache.Clear();
    }

    GameObject LoadRawPrefab(string assetName)
    {
        GameObject asset = bundle.LoadAsset<GameObject>(assetName);
        if (asset == null)
        {
            MelonLogger.Error($"Failed to load hat asset: {assetName}");
            return null;
        }

        asset.hideFlags = HideFlags.DontUnloadUnusedAsset; // survives bundle.Unload(false)
        return asset;
    }

    GameObject SpawnAndParent(string assetName, bool parentToRoot = true)
    {
        try
        {
            if (!prefabCache.TryGetValue(assetName, out var asset))
            {
                asset = bundle.LoadAsset<GameObject>(assetName);
                if (asset != null)
                {
                    asset.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    prefabCache[assetName] = asset;
                }
            }

            if (asset == null)
            {
                MelonLogger.Error($"Failed to load asset: {assetName}");
                return null;
            }

            GameObject instance = parentToRoot
                ? GameObject.Instantiate(asset, campfireSetup.Root.transform)
                : GameObject.Instantiate(asset);

            instance.transform.localPosition = Vector3.zero;
            instance.gameObject.layer = 9;
            return instance;
        }
        catch (Exception e)
        {
            MelonLogger.Error($"Exception while spawning {assetName}: {e}");
            return null;
        }
    }

    public static void ToggleMuteEveryone(bool mute)
    {
        foreach (Player player in Calls.Players.GetAllPlayers())
        {
            player.Controller.gameObject.GetComponentInChildren<PlayerVoiceSystem>().SetRemoteMuteStatus(mute);
        }
    }

    public void ToggleAllCollision(bool state)
    {
        GameObject[] objects =
        {
            campfireSetup.campfire, campfireSetup.barrel, campfireSetup.lute, campfireSetup.tent,
            campfireSetup.lantern, campfireSetup.crate,
            campfireSetup.bench1, campfireSetup.bench2, campfireSetup.bench3, campfireSetup.bench4,
            campfireSetup.bench5, campfireSetup.bench6, campfireSetup.bench7, campfireSetup.bench8
        };

        foreach (GameObject obj in objects)
        {
            if (obj == null) continue;

            foreach (MeshCollider col in obj.GetComponentsInChildren<MeshCollider>(true))
            {
                col.enabled = state;
            }
        }
    }

    // 1.0834 -5.1837 8.7592, 45.523 13.6869 23.4645, -33.1071 -23.3361 -8.3127, 29.914 -21.618 -22.7625
    public struct CampfireSetupSmall
    {
        public GameObject Root;

        public GameObject campfire;
        public GameObject barrel;
        public GameObject lute;
        public GameObject tent;
        public GameObject lantern;
        public GameObject crate;

        public GameObject bench1;
        public GameObject bench2;
        public GameObject bench3;
        public GameObject bench4;
        public GameObject bench5;
        public GameObject bench6;
        public GameObject bench7;
        public GameObject bench8;

        public ToggleButton toggleVisible;
        public ToggleButton toggleSize;
        public ToggleButton toggleFire;
        public ToggleButton toggleMuteEveryone;
        public ToggleButton toggleCollision;
        public ToggleButton toggleBible;

        public GameObject bible;

        public GameObject EdensGateCross0;
        public GameObject EdensGateCross1;
        public GameObject EdensGateCross2;

        public GameObject EpicBook;
    }


    public class ToggleButton
    {
        public GameObject button;
        private GameObject label;
        private GameObject OnOffText;
        private TextMeshPro toggleTextComponent;

        public bool isOn;

        public ToggleButton(Vector3 localPosition, string labelText, string objectName, Transform? parent,
            Action<bool> action, bool defaultValue = false, bool dontDestroyOnLoad = false)
        {
            isOn = defaultValue;
            button = Create.NewButton(
                Vector3.zero,
                Quaternion.identity
            );

            // Create.NewButton doesn't hand the button back at scale 1 (it comes out ~1.69),
            // so force it back to the normal size. Sub-buttons inherit this from their parent.
            button.transform.localScale = Vector3.one;

            // DontDestroyOnLoad only works on root objects; children persist through their parent
            if (dontDestroyOnLoad && parent == null)
            {
                GameObject.DontDestroyOnLoad(button);
            }

            button.name = objectName;
            if (parent != null)
            {
                // worldPositionStays = false: don't let Unity rewrite localScale to "compensate"
                // for the parent's rotation/scale, which is what was stretching the sub-buttons
                button.transform.SetParent(parent, false);
                button.transform.localScale = Vector3.one; // same size as the parent button
            }

            button.transform.localPosition = localPosition;
            button.transform.localRotation = Quaternion.identity;

            Color color = isOn ? Color.green : Color.red;
            string toggleText = isOn ? "On" : "Off";

            OnOffText = Create.NewText(toggleText, 0.7f, color, Vector3.zero, Quaternion.identity);
            OnOffText.name = objectName + " ToggleText";
            OnOffText.transform.SetParent(button.transform, false);
            OnOffText.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            OnOffText.transform.localRotation = Quaternion.Euler(90f, 180f, 0);

            TextMeshPro tmp = OnOffText.GetComponent<TextMeshPro>();
            tmp.text = toggleText;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Overflow;
            toggleTextComponent = tmp;

            OnOffText = Create.NewText(labelText, 0.5f, Color.white, Vector3.zero, Quaternion.identity);
            OnOffText.name = objectName + " label";
            OnOffText.transform.SetParent(button.transform, false);
            OnOffText.transform.localPosition = new Vector3(0f, 0f, -0.16f);
            OnOffText.transform.localRotation = Quaternion.Euler(90, 180, 0);
            label = OnOffText;

            TextMeshPro tmp1 = OnOffText.GetComponent<TextMeshPro>();
            tmp1.text = labelText;
            tmp1.enableWordWrapping = false;
            tmp1.overflowMode = TextOverflowModes.Overflow;

            button.transform.GetChild(0).GetComponent<InteractionButton>().onPressed.AddListener(
                new Action(() =>
                {
                    isOn = !isOn;
                    tmp.text = isOn ? "On" : "Off";
                    tmp.color = isOn ? Color.green : Color.red;

                    action.Invoke(isOn);
                }));
        }

        public ToggleButton(Vector3 localPosition, string labelText, string objectName, GameObject parent,
            Action<bool> action, bool defaultValue = false)
            : this(localPosition, labelText, objectName, parent.transform, action, defaultValue)
        {
        }

        public void ChangeLabel(string text, Color color)
        {
            TextMeshPro tmp = label.GetComponent<TextMeshPro>();
            if (text != null)
            {
                tmp.text = text;
            }

            tmp.color = color;
        }

        /// <summary>
        /// Updates isOn and the button's visual state directly, without invoking the bound action.
        /// Used to silently reset a toggle (e.g. when leaving the Park map) without triggering side effects.
        /// </summary>
        public void SetState(bool state)
        {
            isOn = state;
            if (toggleTextComponent != null)
            {
                toggleTextComponent.text = isOn ? "On" : "Off";
                toggleTextComponent.color = isOn ? Color.green : Color.red;
            }
        }

        public void Rotate(Quaternion rotation)
        {
            button.transform.rotation = rotation;
        }

        public void Destroy()
        {
            GameObject.Destroy(button);
            GameObject.Destroy(label);
        }

        public void SetActive(bool active)
        {
            button.SetActive(active);
        }
    }

    public class LabelButton
    {
        public GameObject button;
        private TextMeshPro textComponent;

        public LabelButton(string labelText, string objectName, Transform parent, Action action)
        {
            button = Create.NewButton(Vector3.zero, Quaternion.identity);
            button.name = objectName;

            if (parent != null)
            {
                button.transform.SetParent(parent, false);

                // The bible is scaled up, so cancel that out to keep the button its normal size
                Vector3 s = parent.lossyScale;
                button.transform.localScale = Vector3.Scale(
                    button.transform.localScale,
                    new Vector3(1f / s.x, 1f / s.y, 1f / s.z));
            }

            button.transform.localPosition = Vector3.zero;
            button.transform.localRotation = Quaternion.identity;

            // Same spot the On/Off text uses in ToggleButton, so the text sits on the button
            GameObject textObj = Create.NewText(labelText, 0.5f, Color.white, Vector3.zero, Quaternion.identity);
            textObj.name = objectName + " label";
            textObj.transform.SetParent(button.transform, false);
            textObj.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            textObj.transform.localRotation = Quaternion.Euler(90f, 180f, 0);

            textComponent = textObj.GetComponent<TextMeshPro>();
            textComponent.text = labelText;
            textComponent.enableWordWrapping = false;
            textComponent.overflowMode = TextOverflowModes.Overflow;

            button.transform.GetChild(0).GetComponent<InteractionButton>().onPressed.AddListener(
                new Action(() => action?.Invoke()));
        }

        public void SetActive(bool active)
        {
            button.SetActive(active);
        }

        public void Destroy()
        {
            GameObject.Destroy(button);
        }
    }
}