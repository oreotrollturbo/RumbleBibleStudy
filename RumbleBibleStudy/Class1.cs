using Il2CppRUMBLE.Interactions.InteractionBase;
using Il2CppRUMBLE.Players;
using Il2CppRUMBLE.Players.Subsystems;
using Il2CppTMPro;
using MelonLoader;
using RumbleModdingAPI.RMAPI;
using UnityEngine;
using BuildInfo = RumbleBibletudy.BuildInfo;

[assembly: MelonInfo(typeof(RumbleBibletudy.Main), BuildInfo.ModName, BuildInfo.ModVersion, BuildInfo.Author)]
[assembly: MelonGame("Buckethead Entertainment", "RUMBLE")]

namespace RumbleBibletudy;

public static class BuildInfo
{
    public const string ModName = "RumbleBibletudy";
    public const string ModVersion = "1.0.1";
    public const string Description = "Shoutout my brother Jeus H Christ";
    public const string Author = "oreotrollturbo";
    public const string Company = "";
}

public class Main : MelonMod
{
    public CampfireSetupSmall campfireSetup;
    
    const string AssetBundlePath = "RumbleBibleStudy.AssetBundles.biblestudy";
    
    public override void OnLateInitializeMelon()
    {
        Actions.onMapInitialized += SceneLoaded;
    }

    private void SceneLoaded(string mapName)
    {
        if (campfireSetup.Root == null)
        {
            SetupBibleStudy();
        }

        bool isPark = mapName == "Park";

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
    }

    public void SetupBibleStudy()
    {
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
        };   //8.0693 -4.7024 -1.7616
        ToggleButton toggleToggleButton = new ToggleButton(new Vector3(8.0693f, -4.4024f, -1.7616f),"Toggle Bible study mode","BibleStudyToggle",(Transform)null,toggleButtonAction,false,true);
        toggleToggleButton.Rotate(Quaternion.Euler(90f, 292.3613f, 0));
        campfireSetup.toggleVisible = toggleToggleButton;
        
        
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
                // Standard Cross layout (4 Benches)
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

            // Force all active benches to point inwards towards the fire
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
        
        // Initialize the default 1x1 bench configuration
        toggleSizeButtonAction(false);
        
        ToggleButton toggleSizeButton = new ToggleButton(new Vector3(-0.4f, 0f, 0.3f),"Toggle last supper","BibleStudyMoreSeats",toggleToggleButton.button.transform,toggleSizeButtonAction,false,true);
        toggleToggleButton.Rotate(Quaternion.Euler(90f, 292.3613f, 0));
        campfireSetup.toggleSize = toggleSizeButton;
        
        Action<bool> toggleFireAction = (state) =>
        { 
           GameObject campfire = campfireSetup.campfire;
           campfire.GetComponent<Light>().enabled = state; 
           
           campfire.transform.GetChild(0).gameObject.SetActive(state);
           campfire.transform.GetChild(1).gameObject.SetActive(state);
        };
        ToggleButton toggleFireButton = new ToggleButton(new Vector3(0.4f, 0f, 0.3f),"Toggle god's presence","BibleStudyToggleFire",toggleToggleButton.button.transform,toggleFireAction,true,true);
        toggleToggleButton.Rotate(Quaternion.Euler(90f, 292.3613f, 0));
        campfireSetup.toggleFire = toggleFireButton;
        
        Action<bool> muteEveryoneAction = (state) =>
        { 
            ToggleMuteEveryone(state);
        };
        ToggleButton toggleMuteEveryone = new ToggleButton(new Vector3(0.0f, 0.04f, 0.65f),"Toggle mute everyone","BibleStudyToggleMuteAll",toggleToggleButton.button.transform,muteEveryoneAction,false,true);
        toggleMuteEveryone.Rotate(Quaternion.Euler(90f, 292.3613f, 0));
        campfireSetup.toggleMuteEveryone = toggleMuteEveryone;
        
        Action<bool> toggleCollisionAction = (state) =>
        {
            ToggleAllCollision(state);
        };
        ToggleButton toggleCollisionButton = new ToggleButton(new Vector3(0f, 0.05f, 0.3f),"Toggle collision","BibleStudyToggleCollision",toggleToggleButton.button.transform,toggleCollisionAction,true,true);
        toggleCollisionButton.Rotate(Quaternion.Euler(90f, 292.3613f, 0));
        campfireSetup.toggleCollision = toggleCollisionButton;
    }

    public void LoadAssets()
    {
        campfireSetup.campfire = SpawnAndParent("Campfire");
        
        campfireSetup.barrel = SpawnAndParent("Barrel");
        campfireSetup.lute = SpawnAndParent("Lute"); 
        campfireSetup.tent = SpawnAndParent("Tent");
        campfireSetup.lantern = SpawnAndParent("Lantern");
        campfireSetup.crate = SpawnAndParent("Crate");
        
        // Original 4 Benches
        campfireSetup.bench1 = SpawnAndParent("Bench");
        campfireSetup.bench2 = SpawnAndParent("Bench");
        campfireSetup.bench3 = SpawnAndParent("Bench");
        campfireSetup.bench4 = SpawnAndParent("Bench");
        
        campfireSetup.bench5 = SpawnAndParent("Bench");
        campfireSetup.bench6 = SpawnAndParent("Bench");
        campfireSetup.bench7 = SpawnAndParent("Bench");
        campfireSetup.bench8 = SpawnAndParent("Bench");
    }
    
    GameObject SpawnAndParent(string assetName)
    {
        var asset = AssetBundles.LoadAssetFromStream<GameObject>(this, AssetBundlePath, assetName);
        if (asset != null)
        {
            MelonLogger.Msg($"Loaded: {assetName}");
            GameObject instance = GameObject.Instantiate(asset);
                
            instance.transform.SetParent(campfireSetup.Root.transform);
            instance.transform.localPosition = Vector3.zero;
            FixShaders(instance);
            instance.gameObject.layer = 9;
            return instance;
        }
        else
        {
            MelonLogger.Error($"Failed to load asset: {assetName}");
            return null;
        }
    }
    
    public static void FixShaders(GameObject spawnedObject)
    {
        string shaderName = "Universal Render Pipeline/Lit";
        
        Shader vanillaShader = Shader.Find(shaderName);

        if (vanillaShader == null)
        {
            MelonLogger.Warning($"Could not find the vanilla shader: {shaderName}. The devs might have renamed or stripped it!");
            return;
        }
        
        Renderer[] allRenderers = spawnedObject.GetComponentsInChildren<Renderer>(true);
        if (spawnedObject.name.Contains("Campfire"))
        {
            allRenderers = new Renderer[] { spawnedObject.GetComponent<Renderer>() };
        }

        foreach (Renderer renderer in allRenderers)
        {
            foreach (Material mat in renderer.materials)
            {
                mat.shader = vanillaShader;
            }
        }
        
        MelonLogger.Msg($"Successfully updated shaders on {spawnedObject.name} to {shaderName}!");
    }

    public static void ToggleMuteEveryone(bool mute)
    {
        foreach (Player player in Calls.Players.GetAllPlayers())
        {
            player.Controller.gameObject.
                GetComponentInChildren<PlayerVoiceSystem>().SetRemoteMuteStatus(mute);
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
    }
    
    
    
    public class ToggleButton
    {
        public GameObject button;
        private GameObject label;
        private GameObject OnOffText;
        private TextMeshPro toggleTextComponent;
        
        public bool isOn;

        public ToggleButton(Vector3 localPosition, string labelText, string objectName, Transform? parent,Action<bool> action,bool defaultValue = false,bool dontDestroyOnLoad = false)
        {
            isOn = defaultValue;
            button = Create.NewButton(
                Vector3.zero,
                Quaternion.identity
            );

            if (dontDestroyOnLoad)
            {
                GameObject.DontDestroyOnLoad(button);
            }

            button.name = objectName;
            if (parent != null)
            {
                button.transform.SetParent(parent, false); 
            }

            button.transform.localPosition = localPosition;
            button.transform.localRotation = Quaternion.Euler(0, 0, 0);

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

        public ToggleButton(Vector3 localPosition, string labelText, string objectName, GameObject parent,Action<bool> action, bool defaultValue = false)
            : this(localPosition, labelText, objectName, parent.transform,action, defaultValue)
        {
        }

        public void ChangeLabel(string text, Color color)
        {
            TextMeshPro tmp = label.GetComponent<TextMeshPro>();
            if (text != null)
            {
                tmp.text = text;
            }

            if (color != null)
            {
                tmp.color = color;
            }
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
}