using System.Collections;
using Il2CppRUMBLE.Players;
using Il2CppTMPro;
using MelonLoader;
using RumbleModdingAPI.RMAPI;
using UnityEngine;

namespace RumbleBibleStudy;

public static class BookText
{
    public static readonly List<string> Pages = new()
    {
        "Day 1<br><br> I have discovered some strangely <i>glitchy</i> areas in the park and figured" +
        "I should keep track of them here in case I find something interesting, the anomalies seem to happen mostly around dark areas." +
        "There isn't really a way to tell where they are without modding tools like unity explorer. These areas seem to have glitched collision components," +
        "seems to be some kind of unity issue cause it happens when unmodded as well.",
        
        "Day 2<br><br>"+
        "After further study I have noticed these components shouldn't be here at all, all collision is kept under its"+
        "own parent object in the scene, these are for some reason part of the visual object. Trying to look into them"+
        "with unity explorer just crashes my game in a really weird way I haven't seen before, it like flashes some kind of" +
        "yellow object and then closes without leaving any crash logs",
        
        "Day 3<br><br>" +
        "I dont think I will find out much more from Untiy explorer, I have been trying stuff for hours. Tomorrow I will go find one in game.",
        
        "Day 4<br><br>" +
        "I am at the a spot that seems to be glitched. Doesn't look much different from everything else, although the floor feels wei"
    };
}

/// <summary>
/// Runs the backrooms sequence. Lives in its own static coroutine (not on PagedBook) because the
/// book deactivates itself, which would otherwise kill the sequence.
/// </summary>
public static class BackroomsSequence
{
    public static bool Started;

    private const float StartDelay = 3.1f;
    private const float MapColliderOffTime = 4f;
    private const float EscapeY = -38f;

    public static void Begin(GameObject book)
    {
        if (Started) return;
        Started = true;
        book.transform.GetChild(2).gameObject.SetActive(false);
        MelonCoroutines.Start(Run(book));
    }

    private static IEnumerator Run(GameObject book)
    {
        yield return new WaitForSeconds(StartDelay);

        GameObject heaven = Main.heavenIsh;
        if (heaven == null) yield break;

        // Disable the map colliders (SCENE's second child)
        GameObject scene = GameObject.Find("SCENE");
        GameObject mapColliders = scene != null && scene.transform.childCount > 1
            ? scene.transform.GetChild(1).gameObject
            : null;

        // Same as RealScenery: put every collider on layer 9
        foreach (Collider c in heaven.GetComponentsInChildren<Collider>(true))
            c.gameObject.layer = 9;

        if (mapColliders != null) mapColliders.SetActive(false);

        GameObjects.Park.SCENE.ParkVIsta.GetGameObject().SetActive(false);
        GameObjects.Park.SCENEVFXSFX.GetGameObject().SetActive(false);


        GameObject bounds = GameObjects.Park.LOGIC.Bounds.SceneBoundaryPlayerGYM.GetGameObject();
        Vector3 originalBoundsScale = Vector3.one;
        if (bounds != null)
        {
            originalBoundsScale = bounds.transform.localScale;
            bounds.transform.localScale = originalBoundsScale * 10f;
        }

        bool originalBackfaces = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;

        heaven.SetActive(true);

        yield return new WaitForSeconds(MapColliderOffTime);
        if (mapColliders != null) mapColliders.SetActive(true);
        
        GameObjects.Park.SCENE.PARK.GetGameObject().SetActive(false);

        // Wait for the player to fall in, then climb back out (respawn)
        bool hasFallen = false;
        while (true)
        {
            yield return null;

            var player = Calls.Players.GetLocalPlayer();
            if (player == null || player.Controller == null) continue;

            float y = player.Controller.gameObject.transform.position.y;

            if (y < EscapeY) hasFallen = true;
            else if (hasFallen) break;   // went back above -38 after falling = escaped
        }

        // Escaped: never show the book / backrooms again
        File.Create(PagedBook.ConfirmationFile).Dispose();
        GameObjects.Park.LOGIC.Bounds.SceneBoundaryPlayerGYM.GetGameObject().SetActive(true);
        if (bounds != null) bounds.transform.localScale = originalBoundsScale;
        Physics.queriesHitBackfaces = originalBackfaces;
        heaven.SetActive(false);
        GameObjects.Park.SCENEVFXSFX.GetGameObject().SetActive(true);
        GameObjects.Park.SCENE.PARK.GetGameObject().SetActive(true);
        GameObjects.Park.SCENE.ParkVIsta.GetGameObject().SetActive(true);
        if (book != null) book.SetActive(false);   // OnEnable keeps it hidden from now on
    }
}

/// <summary>
/// Lives on an object that stays active (the BibleStudy root), so it keeps checking the crosses
/// while the book itself is hidden. Once all three have been in view, it switches the book on.
/// </summary>
[RegisterTypeInIl2Cpp]
public class CrossWatcher : MonoBehaviour
{
    public CrossWatcher(IntPtr ptr) : base(ptr)
    {
    }

    private static readonly bool[] seen = new bool[3];
    public static bool AllSeen => seen[0] && seen[1] && seen[2];

    public GameObject book;

    private readonly Renderer[] renderers = new Renderer[3];

    /// <summary>How close (in meters) the player has to be to a cross, while looking at it, for it to count as seen.</summary>
    public static float DistanceToSee = 10f;
    private bool alreadyRead;

    private void Start()
    {
        alreadyRead = File.Exists(PagedBook.ConfirmationFile);
        CacheRenderers();
    }

    private void Update()
    {
        if (alreadyRead)
        {
            enabled = false;
            return;
        }

        if (AllSeen)
        {
            book.SetActive(true);
            enabled = false;
            return;
        }

        Camera cam = Camera.main;

        for (int i = 0; i < renderers.Length; i++)
        {
            if (seen[i] || !IsInView(cam, renderers[i])) continue;

            seen[i] = true;
        }

        if (AllSeen)
        {
            book.SetActive(true);
            enabled = false;
        }
    }

    private void CacheRenderers()
    {
        var setup = Main.campfireSetup;
        GameObject[] crosses = { setup.EdensGateCross0, setup.EdensGateCross1, setup.EdensGateCross2 };

        for (int i = 0; i < crosses.Length; i++)
        {
            if (renderers[i] == null && crosses[i] != null)
                renderers[i] = crosses[i].GetComponentInChildren<Renderer>(true);
        }
    }
    private static bool IsInView(Camera cam, Renderer r)
    {
        if (!r.gameObject.activeInHierarchy || !r.enabled) return false;

        // Too far away doesn't count, no matter where they're looking
        Vector3 closest = r.bounds.ClosestPoint(cam.transform.position);
        if (Vector3.Distance(cam.transform.position, closest) > DistanceToSee) return false;

        Vector3 vp = cam.WorldToViewportPoint(r.bounds.center);
        return vp.z > 0f
               && vp.x >= 0f && vp.x <= 1f
               && vp.y >= 0f && vp.y <= 1f;
    }
}

[RegisterTypeInIl2Cpp]
public class PagedBook : MonoBehaviour
{
    public PagedBook(IntPtr ptr) : base(ptr)
    {
    }

    public static readonly string ConfirmationFile = BibleSettings.UserDataPath + "/IveReadTheBook ;)";

    private Transform textTransform;
    private Quaternion spawnOffset;
    private TMP_Text verseText;

    public Main.LabelButton previousButton;
    public Main.LabelButton nextButton;

    public int currentPage;

    private const float holdThreshold = 0.9f;
    private const float releaseThreshold = 0.1f;
    public float grabDistance = 0.12f;
    public float positionSmoothTime = 0.02f;
    public float rotationSmoothing = 13f;

    private bool isHolding;
    private bool holdingWithRight;
    private Transform heldHand;
    private Vector3 handLocalOffset;
    private Quaternion handLocalRotOffset;
    private Vector3 velocity = Vector3.zero;
    private Quaternion smoothedRot;
    private float prevRightTrigger;
    private float prevLeftTrigger;
    private Renderer cachedRenderer;

    public bool IsHolding => isHolding;

    private bool hasSavedPosition;
    private Vector3 savedPosition;
    private Quaternion savedRotation;

    private static int PageCount => BookText.Pages.Count;

    private void Awake()
    {
        textTransform = transform.GetChild(1);
        spawnOffset = Quaternion.Inverse(GetHeadingFrame()) * textTransform.rotation;
        cachedRenderer = GetComponentInChildren<Renderer>(true);

        verseText = textTransform.GetComponentInChildren<TMP_Text>(true);
        if (verseText == null) MelonLogger.Error("[PagedBook] No TMP_Text found under child 1, can't show pages.");

        previousButton = new Main.LabelButton("Previous", "PagedBookPreviousButton", transform, OnPreviousPressed);
        nextButton = new Main.LabelButton("Next", "PagedBookNextButton", transform, OnNextPressed);

        previousButton.button.transform.SetParent(transform, true);
        nextButton.button.transform.SetParent(transform, true);

        previousButton.button.transform.localPosition = new Vector3(-0.029f, 0f, 0.023f);
        previousButton.button.transform.localScale = new Vector3(0.0477f, 0.0277f, 0.0578f);
        previousButton.button.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);

        nextButton.button.transform.localPosition = new Vector3(0.029f, 0f, 0.023f);
        nextButton.button.transform.localScale = new Vector3(0.0477f, 0.0277f, 0.0578f);
        nextButton.button.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);
        
        Refresh();
    }

    private void Start()
    {
        if (!hasSavedPosition) SetSavedPose(transform.position, transform.rotation);
    }

    private void OnPreviousPressed()
    {
        if (currentPage <= 0) return;
        currentPage--;
        Refresh();
    }

    private void OnNextPressed()
    {
        if (currentPage >= PageCount - 1) return;
        currentPage++;
        Refresh();
    }
    
    private void DeletePermanently()
    {
        File.Create(ConfirmationFile).Dispose();
        gameObject.SetActive(false);
    }

    public void SetPage(int page)
    {
        currentPage = page;
        Refresh();
    }

    private void Refresh()
    {
        if (PageCount == 0)
        {
            if (verseText != null) verseText.text = "";
            previousButton?.button.SetActive(false);
            nextButton?.button.SetActive(false);
            return;
        }

        currentPage = Mathf.Clamp(currentPage, 0, PageCount - 1);

        if (verseText != null)
        {
            verseText.text = BookText.Pages[currentPage];
        }

        bool isLast = currentPage == PageCount - 1;

        // Reaching the last page (Day 4) kicks off the backrooms sequence
        if (isLast) BackroomsSequence.Begin(gameObject);

        previousButton?.button.SetActive(currentPage > 0);
        nextButton?.button.SetActive(!isLast);

    }

    public void SetSavedPose(Vector3 position, Quaternion rotation)
    {
        savedPosition = position;
        savedRotation = rotation;
        hasSavedPosition = true;
    }

    private void OnEnable()
    {
        if (!CrossWatcher.AllSeen) //File.Exists(ConfirmationFile) || 
        {
            gameObject.SetActive(false);
            return;
        }

        if (hasSavedPosition)
        {
            transform.position = savedPosition;
            transform.rotation = savedRotation;
        }

        isHolding = false;
        velocity = Vector3.zero;

        Refresh();
    }

    private void OnDisable()
    {
        if (isHolding) EndHold();
    }

    private void FixedUpdate()
    {
        Player player = Calls.Players.GetLocalPlayer();
        if (player == null || player.Controller == null) return;

        float rightTrigger = Calls.ControllerMap.RightController.GetTrigger();
        float leftTrigger = Calls.ControllerMap.LeftController.GetTrigger();

        bool rightPressed = rightTrigger > holdThreshold && prevRightTrigger <= holdThreshold;
        bool leftPressed = leftTrigger > holdThreshold && prevLeftTrigger <= holdThreshold;
        prevRightTrigger = rightTrigger;
        prevLeftTrigger = leftTrigger;

        if (!isHolding)
        {
            if (rightPressed)
            {
                Transform hand = GetHand(player, true);
                if (hand != null && IsHandCloseEnough(hand.position)) Grab(hand, true);
            }
            else if (leftPressed)
            {
                Transform hand = GetHand(player, false);
                if (hand != null && IsHandCloseEnough(hand.position)) Grab(hand, false);
            }
        }
        else
        {
            float trigger = holdingWithRight ? rightTrigger : leftTrigger;
            if (trigger <= releaseThreshold || heldHand == null) Release();
        }
    }

    private void LateUpdate()
    {
        if (isHolding && heldHand != null)
        {
            Vector3 idealPos = heldHand.TransformPoint(handLocalOffset);
            Quaternion idealRot = heldHand.rotation * handLocalRotOffset;

            transform.position = Vector3.SmoothDamp(
                transform.position, idealPos, ref velocity, positionSmoothTime);

            smoothedRot = Quaternion.Slerp(
                smoothedRot, idealRot, Time.deltaTime * rotationSmoothing);
            transform.rotation = smoothedRot;
        }

        textTransform.rotation = GetHeadingFrame() * spawnOffset;
    }

    private void Grab(Transform hand, bool rightHand)
    {
        Vector3 posOffset = hand.InverseTransformPoint(transform.position);
        Quaternion rotOffset = Quaternion.Inverse(hand.rotation) * transform.rotation;

        heldHand = hand;
        holdingWithRight = rightHand;
        handLocalOffset = posOffset;
        handLocalRotOffset = rotOffset;

        smoothedRot = transform.rotation;
        velocity = Vector3.zero;
        isHolding = true;
    }

    private void EndHold()
    {
        isHolding = false;
        heldHand = null;
        velocity = Vector3.zero;
    }

    private void Release()
    {
        EndHold();
        if (hasSavedPosition)
            transform.SetPositionAndRotation(savedPosition, savedRotation);
    }

    private bool IsHandCloseEnough(Vector3 handPos)
    {
        Vector3 closest = cachedRenderer != null
            ? cachedRenderer.bounds.ClosestPoint(handPos)
            : transform.position;
        return Vector3.Distance(closest, handPos) <= grabDistance;
    }

    private Transform GetHand(Player p, bool right)
    {
        return p.Controller.gameObject.transform.GetChild(2).GetChild(right ? 2 : 1);
    }

    private Quaternion GetHeadingFrame()
    {
        Vector3 dir = transform.forward;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f)
        {
            dir = transform.up;
            dir.y = 0f;
        }

        if (dir.sqrMagnitude < 0.0001f) return Quaternion.identity;

        return Quaternion.LookRotation(dir.normalized, Vector3.up);
    }
}