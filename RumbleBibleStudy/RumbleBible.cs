using System.Collections;
using Il2CppInterop.Runtime.Attributes;
using Il2CppRUMBLE.Players;
using Il2CppTMPro;
using MelonLoader;
using RumbleModdingAPI.RMAPI;
using UnityEngine;

namespace RumbleBibleStudy;

[RegisterTypeInIl2Cpp]
public class RumbleBible : MonoBehaviour
{
    public RumbleBible(IntPtr ptr) : base(ptr) {}

    public static Vector3 defaultBiblePosition = new (7.9737f, -5.0824f, -0.9218f);
    public static Quaternion defaultBibleRotation = Quaternion.Euler(53.6758f, 288.9435f, 180f);

    private Transform textTransform;
    private Quaternion spawnOffset;

    private const int maxCharAmmount = 418;
    
    public Main.LabelButton previousButton;
    public Main.LabelButton nextButton;
    public Main.LabelButton oreoButton;
    public Main.LabelButton networkedButton;
    private TMP_Text networkedLabel;
    
    public bool isLocal;
    public int ownerActor;
    
    public bool networked = true;

    public BibleTranslation translation => BibleSettings.Translation;
    public BibleBook book = BibleBook.John;
    public int chapter = 3;
    public int verse = 16;
    public bool oreoMode;       

    private TMP_Text verseText;
    private string pendingText;     
    private int requestId;          
    private int lastShownVerse;     // last verse of the batch currently on screen (written from the fetch thread)

    // ───────── Appear / disappear effect ─────────
    private const float AppearStartOpacity = 2f; 
    private const float AppearDelay = 0f;        
    private const float AppearDuration = 1.1f;   
    private const float DisappearDuration = 0.6f;

    private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
    private Material haloMaterial;
    private object appearRoutine;
    private bool disappearing;

    public bool IsDisappearing => disappearing;

    // ───────── Grab settings ─────────
    private const float holdThreshold = 0.9f;
    private const float releaseThreshold = 0.1f;
    public float grabDistance = 0.12f;          // distance from the bible's bounds to the hand
    public float positionSmoothTime = 0.02f;
    public float rotationSmoothing = 13f;

    // ───────── Grab state ─────────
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
    

    private void Awake()
    {
        textTransform = transform.GetChild(1);
        spawnOffset = Quaternion.Inverse(GetHeadingFrame()) * textTransform.rotation;
        cachedRenderer = GetComponentInChildren<Renderer>(true);

        verseText = textTransform.GetComponentInChildren<TMP_Text>(true);
        if (verseText == null) MelonLogger.Error("[RumbleBible] No TMP_Text found under child 1, can't show verses.");
        
        previousButton = new Main.LabelButton("Previous", "BiblePreviousButton", transform, OnPreviousPressed);
        nextButton = new Main.LabelButton("Next", "BibleNextButton", transform, OnNextPressed);
        oreoButton = new Main.LabelButton("oreo mode", "BibleOreoButton", transform, OnOreoPressed);
        networkedButton = new Main.LabelButton("networked", "BibleNetworkedButton", transform, OnNetworkedPressed);
        
        previousButton.button.transform.SetParent(transform, true);
        nextButton.button.transform.SetParent(transform, true);
        oreoButton.button.transform.SetParent(transform, true);
        networkedButton.button.transform.SetParent(transform, true);
        
        previousButton.button.transform.localPosition = new Vector3(-0.029f, 0f, 0.023f);
        previousButton.button.transform.localScale = new Vector3(0.0477f, 0.0277f, 0.0578f);
        previousButton.button.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);
        
        nextButton.button.transform.localPosition = new Vector3(0.029f, 0f, 0.023f);
        nextButton.button.transform.localScale = new Vector3(0.0477f, 0.0277f, 0.0578f);
        nextButton.button.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);

        oreoButton.button.transform.localPosition = new Vector3(0.0145f, 0f, 0.023f);
        oreoButton.button.transform.localScale = new Vector3(0.0477f, 0.0277f, 0.0578f);
        oreoButton.button.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);

        networkedButton.button.transform.localPosition = new Vector3(-0.0145f, 0f, 0.023f);
        networkedButton.button.transform.localScale = new Vector3(0.0477f, 0.0277f, 0.0578f);
        networkedButton.button.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);

        networkedLabel = networkedButton.button.GetComponentInChildren<TMP_Text>(true);
        UpdateNetworkedVisual();
    }
    
    private int navBusy;         
    private BibleRef pendingNav; 

    private void OnPreviousPressed()
    {
        if (!disappearing) _ = NavigateAsync(false);
    }

    private void OnNextPressed()
    {
        if (!disappearing) _ = NavigateAsync(true);
    }

    private void OnOreoPressed()
    {
        if (disappearing) return;
        bool newOreo = !oreoMode;
        BibleSettings.SaveOreoMode(newOreo);
        BibleNetwork.ChangeReference(book, chapter, verse, newOreo);
    }

    private void OnNetworkedPressed()
    {
        if (!disappearing) BibleNetwork.ToggleLocalNetworked();
    }

    /// <summary>Turns sharing on/off for the local player. Turning it on jumps straight to what everyone else is reading.</summary>
    public void SetNetworked(bool value)
    {
        networked = value;
        if (value) BibleNetwork.CatchUp();
        BibleNetwork.RefreshNetworkedVisuals();
    }

    public void UpdateNetworkedVisual()
    {
        if (networkedLabel == null) return;
        networkedLabel.color = BibleNetwork.IsLocalNetworked ? Color.green : Color.red;
    }

    private BibleTranslation ActiveTranslation => oreoMode ? BibleTranslation.SBLGNT : translation;

    private BibleTranslation NavTranslation => translation == BibleTranslation.SBLGNT ? BibleTranslation.BSB : translation;

    // The translation whose verse lengths decide how a page is filled when going backwards
    private BibleTranslation MeasureTranslation =>
        oreoMode && book.IsNewTestament() ? BibleTranslation.SBLGNT : NavTranslation;

    private async Task NavigateAsync(bool forward)
    {
        if (Interlocked.CompareExchange(ref navBusy, 1, 0) != 0) return;

        BibleTranslation t = NavTranslation;
        BibleBook b = book;
        int c = chapter, v = verse;
        int shownEnd = Volatile.Read(ref lastShownVerse);

        try
        {
            BibleRef target = forward
                // Skip everything on screen: continue after the last displayed verse
                ? await BibleApi.GetNextAsync(t, b, c, shownEnd).ConfigureAwait(false)
                : await BibleApi.GetPreviousBatchStartAsync(t, MeasureTranslation, b, c, v, maxCharAmmount).ConfigureAwait(false);

            if (target != null) Interlocked.Exchange(ref pendingNav, target);
        }
        catch (Exception e)
        {
            MelonLogger.Error($"[RumbleBible] Navigation failed: {e.Message}");
        }
        finally
        {
            Interlocked.Exchange(ref navBusy, 0);
        }
    }

    // ───────── Verse fetching ─────────

    /// <summary>Call this from the settings menu when the book/chapter/verse selection changes.</summary>
    public void SetReference(BibleBook newBook, int newChapter, int newVerse)
    {
        book = newBook;
        chapter = newChapter;
        verse = newVerse;
        ShowCurrentVerse();
    }

    /// <summary>Applies the shared reference pushed by BibleNetwork (local button press or remote RPC).</summary>
    public void Apply(BibleBook newBook, int newChapter, int newVerse, bool oreo)
    {
        book = newBook;
        chapter = newChapter;
        verse = newVerse;
        oreoMode = oreo;
        ShowCurrentVerse();
    }

    /// <summary>Fetches as many verses as fit, starting at the current reference, and puts them on the text box.</summary>
    public void ShowCurrentVerse()
    {
        int id = Interlocked.Increment(ref requestId);
        Volatile.Write(ref lastShownVerse, verse);   // until the batch loads, "next" skips just this verse
        SetText($"{book.DisplayName()} {chapter}:{verse}\n\nLoading...");

        // Copy to locals so a later change to the fields can't affect this request
        BibleTranslation t = ActiveTranslation;
        BibleBook b = book;
        int c = chapter, v = verse;
        _ = FetchVerseAsync(id, t, b, c, v);
    }

    private async Task FetchVerseAsync(int id, BibleTranslation t, BibleBook b, int c, int v)
    {
        // Runs off the main thread: no Unity / Il2Cpp objects in here, just hand the string over.
        BibleBatch batch = await BibleApi.GetVersesAsync(t, b, c, v, maxCharAmmount).ConfigureAwait(false);

        if (id != Volatile.Read(ref requestId)) return; // a newer request replaced this one

        Volatile.Write(ref lastShownVerse, batch.Last);

        string range = batch.Last > batch.First ? $"{batch.First}-{batch.Last}" : batch.First.ToString();
        Interlocked.Exchange(ref pendingText, $"{b.DisplayName()} {c}:{range} ({t.ShortName()})\n\n{batch.Text}");
    }

    private void SetText(string text)
    {
        if (verseText != null) verseText.text = text;
    }
    
    private void OnEnable()
    {
        disappearing = false;
        transform.position = defaultBiblePosition;
        transform.rotation = defaultBibleRotation;
        isHolding = false;
        velocity = Vector3.zero;

        StartAppearEffect();
        ShowCurrentVerse();
    }

    private void OnDisable()
    {
        if (isHolding) EndHold();
        if (appearRoutine != null) MelonCoroutines.Stop(appearRoutine);
        appearRoutine = null;
        disappearing = false; // disabled or destroyed from outside mid-fade
    }

    private void OnDestroy()
    {
        if (haloMaterial != null) Destroy(haloMaterial); // .material made a copy that Destroy(gameObject) leaves behind
    }

    // ───────── Appear / disappear effect ─────────

    private Renderer haloRenderer;

    private bool EnsureHaloMaterial()
    {
        if (haloMaterial != null && haloRenderer != null) return true;

        if (transform.childCount <= 2)
        {
            MelonLogger.Warning("[RumbleBible] No child 2 (AppearEffect) found.");
            return false;
        }

        Transform effectTransform = transform.GetChild(2);
        haloRenderer = effectTransform.GetComponent<Renderer>();
        if (haloRenderer == null)
        {
            MelonLogger.Warning("[RumbleBible] AppearEffect has no Renderer.");
            return false;
        }

        haloMaterial = haloRenderer.material;
        if (haloMaterial == null || !haloMaterial.HasProperty(OpacityId))
        {
            MelonLogger.Warning("[RumbleBible] AppearEffect material missing _Opacity property.");
            return false;
        }

        return true;
    }

    private void StartAppearEffect()
    {
        if (!EnsureHaloMaterial()) return;

        haloRenderer.gameObject.SetActive(true);
        haloRenderer.enabled = true;

        if (appearRoutine != null) MelonCoroutines.Stop(appearRoutine);
        appearRoutine = MelonCoroutines.Start(AppearRoutine());
    }

    [HideFromIl2Cpp]
    private IEnumerator AppearRoutine()
    {
        if (!EnsureHaloMaterial()) yield break;

        haloMaterial.SetFloat(OpacityId, AppearStartOpacity);

        for (float t = 0f; t < AppearDelay + AppearDuration; t += Time.deltaTime)
        {
            yield return null;
            if (this == null || haloMaterial == null) yield break;

            float k = Mathf.Clamp01((t - AppearDelay) / AppearDuration);
            haloMaterial.SetFloat(OpacityId, Mathf.Lerp(AppearStartOpacity, 0f, k));
        }

        if (haloMaterial != null) haloMaterial.SetFloat(OpacityId, 0f);
        appearRoutine = null;
    }


    private void FixedUpdate()
    {
        if (!isLocal)
        {
            UpdateRemote();
            return;
        }

        if (disappearing) return; // already released, don't let the player grab a bible that is going away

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
        string pending = Interlocked.Exchange(ref pendingText, null);
        if (pending != null) SetText(pending);

        BibleRef nav = Interlocked.Exchange(ref pendingNav, null);
        if (nav != null)
        {
            BibleNetwork.ChangeReference(nav.Book, nav.Chapter, nav.Verse, oreoMode);
            BibleSettings.SavePosition(nav.Book, nav.Chapter, nav.Verse);
        }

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

    // ───────── Local grabbing ─────────

    private void Grab(Transform hand, bool rightHand)
    {
        // Keep the grab point where the hand touched it, so it doesn't snap
        Vector3 posOffset = hand.InverseTransformPoint(transform.position);
        Quaternion rotOffset = Quaternion.Inverse(hand.rotation) * transform.rotation;

        BeginHold(hand, rightHand, posOffset, rotOffset);
        BibleNetwork.SendGrab(rightHand, posOffset, rotOffset);
    }

    private void BeginHold(Transform hand, bool rightHand, Vector3 posOffset, Quaternion rotOffset)
    {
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
        BibleNetwork.SendRelease(transform.position, transform.rotation);
    }

    /// <summary>Re-sends the current grab so a late joiner sees the bible in someone's hand.</summary>
    public void BroadcastHoldState()
    {
        if (!isLocal || !isHolding) return;
        BibleNetwork.SendGrab(holdingWithRight, handLocalOffset, handLocalRotOffset);
    }

    // ───────── Remote copies ─────────

    /// <summary>A remote player grabbed their copy: follow their hand.</summary>
    public void RemoteGrab(bool rightHand, Vector3 posOffset, Quaternion rotOffset)
    {
        Player owner = BibleNetwork.FindPlayer(ownerActor);
        if (owner == null) return;

        Transform hand = GetHand(owner, rightHand);
        if (hand == null) return;

        BeginHold(hand, rightHand, posOffset, rotOffset);
    }

    /// <summary>A remote player let go: stop following and settle at the final pose they sent.</summary>
    public void RemoteRelease(Vector3 position, Quaternion rotation)
    {
        EndHold();
        transform.SetPositionAndRotation(position, rotation);
    }

    private void UpdateRemote()
    {
        // The hand we were following disappeared (player left / respawned): just let go where we are
        if (isHolding && heldHand == null) EndHold();
    }

    // ───────── Helpers ─────────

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