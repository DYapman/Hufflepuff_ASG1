using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using TMPro;

public class ARPetManager : MonoBehaviour
{
    public static ARPetManager Instance;

    [Header("Pup Info")]
    public string dogName = "Hufflepuff";

    [Header("AR Manager (Drag XR Origin Here)")]
    public ARTrackedImageManager trackedImageManager;

    [Header("3D Prefabs")]
    public GameObject dogPrefab;
    public GameObject toyPrefab;
    public GameObject foodBowlPrefab;          // Drag your textured FoodBowlPrefab here

    [Header("Food Bowl Settings (Tweak Position Here!)")]
    public float bowlForwardOffset = 0.45f;    // Distance in front of Hufflepuff's chest/mouth
    public float bowlHeightOffset = 0.0f;      // Raise/lower slightly if bowl sinks into floor
    public float bowlShowDuration = 2.8f;      // How long the bowl stays while he eats

    [Header("Leveling & Pacing (Tweak Anytime in Inspector!)")]
    public int maxLevel = 5;                   // Change to 10 if you want a longer goal
    public int xpPerLevel = 60;                // Higher = slower leveling
    public int feedXP = 10;
    public int bathXP = 15;
    public int toyXP = 15;
    public int walkXP = 5;
    public float feedCooldown = 2.8f;          // Wait for chewing animation before next feed

    [Header("Toy Chase Settings")]
    public float toyChaseSpeed = 1.0f;         // How fast Hufflepuff runs to the ball
    public float toyReachDistance = 0.35f;     // How close he gets before playing

    [Header("HUDPanel UI")]
    public TextMeshProUGUI levelText;          // e.g. "Level 1"
    public TextMeshProUGUI xpText;             // e.g. "15 / 60 XP"
    public Slider xpSlider;
    public TextMeshProUGUI instructionText;
    public GameObject feedbackPill;            // The coral pill object
    public TextMeshProUGUI feedbackText;       // Text inside the coral pill
    public GameObject careButtonsGroup;        // The bottom cream Care card

    [Header("Bath Swipe Bubbles UI")]
    public RectTransform bubbleArea;           // Empty box inside HUDPanel
    public GameObject bubbleUIPrefab;          // UI Image prefab with your bubble sprite
    public TextMeshProUGUI bubbleCountText;    // Optional dedicated counter (can leave empty!)
    public int bubblesToPop = 6;               // How many bubbles to swipe off
    public AudioClip bubblePopSound;           // Optional pop sound

    [Header("GraduationPanel UI")]
    public GameObject graduationPanel;
    public TMP_InputField pledgeInput;

    private DogBehaviour activeDog;
    private GameObject activeToy;
    private GameObject activeFoodBowl;

    private bool hasSpawnedDog = false;
    private bool hasSpottedToy = false;
    private bool isToyVisible = false;         // True when real AR Toy_Card is tracked
    private bool isEditorToyActive = false;    // True when ball is spawned via 'T' key in Editor
    private bool isPlayingWithToy = false;
    private bool isEating = false;             // Keeps Hufflepuff standing at his bowl while eating
    private float toyPlayCooldown = 0f;
    private float feedCooldownTimer = 0f;
    private float editorToySide = 1f;          // Alternates left/right in Editor so he runs across

    private Coroutine hideBowlCoroutine;

    private int dogLevel = 1;
    private int currentXP = 0;
    private bool isBathing = false;
    private float walkTimer = 0f;
    private float feedbackHideTimer = 0f;

    private class ActiveBubble
    {
        public RectTransform rect;
        public Vector2 basePos;
        public float phase;
    }

    private readonly List<ActiveBubble> activeBubbles = new List<ActiveBubble>();
    private Canvas parentCanvas;

    private void Awake()
    {
        Instance = this;
    }

    private void OnEnable()
    {
        if (trackedImageManager != null)
            trackedImageManager.trackablesChanged.AddListener(OnImagesChanged);
    }

    private void OnDisable()
    {
        if (trackedImageManager != null)
            trackedImageManager.trackablesChanged.RemoveListener(OnImagesChanged);
    }

    private void Start()
    {
        if (bubbleArea != null)
            parentCanvas = bubbleArea.GetComponentInParent<Canvas>();

        ResetExperienceUI();
    }

    // Called by FirebaseManager right after Login / Register / Guest
    public void ApplyLoadedProgress(int savedLevel, int savedXP, bool showWelcomeBack)
    {
        dogLevel = Mathf.Clamp(savedLevel, 1, maxLevel);
        currentXP = Mathf.Clamp(savedXP, 0, xpPerLevel);

        if (dogLevel >= maxLevel)
        {
            currentXP = xpPerLevel;
            if (graduationPanel != null) graduationPanel.SetActive(true);
            if (careButtonsGroup != null) careButtonsGroup.SetActive(false);
            if (instructionText != null)
                instructionText.text = $"Graduated! {dogName} reached Level {maxLevel}!";
        }
        else
        {
            if (graduationPanel != null) graduationPanel.SetActive(false);
            if (showWelcomeBack)
                ShowFeedback($"Welcome back! Level {dogLevel} ({currentXP}/{xpPerLevel} XP)");
        }

        UpdateHUD();
    }

    private void OnImagesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> args)
    {
        if (FirebaseManager.Instance != null && !FirebaseManager.Instance.hudPanel.activeInHierarchy)
            return;

        foreach (var img in args.added) HandleImage(img);
        foreach (var img in args.updated) HandleImage(img);
        foreach (var kvp in args.removed)
        {
            if (kvp.Value != null && IsToyCardName(kvp.Value.referenceImage.name))
                HideToy();
        }
    }

    private bool IsToyCardName(string imageName)
    {
        return imageName == "Toy_Card" || imageName == "Treat_Card";
    }

    private void HandleImage(ARTrackedImage img)
    {
        // 1. DOG HOUSE BROCHURE -> Spawns Hufflepuff upright once
        if (img.referenceImage.name == "Brochure_Card" && img.trackingState == TrackingState.Tracking && !hasSpawnedDog)
        {
            SpawnDogAt(img.transform.position);
        }

        // 2. TOY CARD -> Awareness (+5) & Dog Runs to Play (+5)
        if (IsToyCardName(img.referenceImage.name) && toyPrefab != null)
        {
            if (img.trackingState == TrackingState.Tracking)
            {
                if (activeToy == null)
                    activeToy = Instantiate(toyPrefab, img.transform.position, img.transform.rotation);
                else
                {
                    activeToy.SetActive(true);
                    activeToy.transform.SetPositionAndRotation(img.transform.position, img.transform.rotation);
                }

                isToyVisible = true;
                isEditorToyActive = false;
                HandleToyAwareness();
            }
            else
            {
                HideToy();
            }
        }
    }

    private void HideToy()
    {
        isToyVisible = false;
        isEditorToyActive = false;
        hasSpottedToy = false;
        if (activeToy != null) activeToy.SetActive(false);
    }

    private void SpawnFoodBowlInFrontOfDog()
    {
        if (foodBowlPrefab == null || activeDog == null) return;

        // Place the bowl flat on the floor right in front of Hufflepuff's nose
        Vector3 flatForward = Vector3.ProjectOnPlane(activeDog.transform.forward, Vector3.up).normalized;
        if (flatForward.sqrMagnitude < 0.01f) flatForward = Vector3.forward;

        Vector3 bowlPos = activeDog.transform.position
                          + flatForward * bowlForwardOffset
                          + Vector3.up * bowlHeightOffset;
        Quaternion bowlRot = Quaternion.Euler(0f, activeDog.transform.eulerAngles.y, 0f);

        if (activeFoodBowl == null)
        {
            activeFoodBowl = Instantiate(foodBowlPrefab, bowlPos, bowlRot);
        }
        else
        {
            activeFoodBowl.SetActive(true);
            activeFoodBowl.transform.SetPositionAndRotation(bowlPos, bowlRot);
        }

        if (hideBowlCoroutine != null)
            StopCoroutine(hideBowlCoroutine);
        hideBowlCoroutine = StartCoroutine(HideFoodBowlAfterDelay(bowlShowDuration));
    }

    private IEnumerator HideFoodBowlAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        HideFoodBowl();
    }

    private void HideFoodBowl()
    {
        isEating = false;
        if (hideBowlCoroutine != null)
        {
            StopCoroutine(hideBowlCoroutine);
            hideBowlCoroutine = null;
        }
        if (activeFoodBowl != null)
            activeFoodBowl.SetActive(false);
    }

    // Object Awareness (+5 ITD): Dog notices the Toy Card the moment it enters view
    private void HandleToyAwareness()
    {
        if (!hasSpawnedDog || activeDog == null || hasSpottedToy || dogLevel >= maxLevel) return;

        hasSpottedToy = true;
        StopBathingState();
        HideFoodBowl();
        LookDogAt(activeToy.transform.position);
        PlaySFX(activeDog.barkSound);
        ShowFeedback($"{dogName} spotted the ball! Here he comes!");
    }

    private void SpawnDogAt(Vector3 spawnPos)
    {
        hasSpawnedDog = true;
        GameObject spawned = Instantiate(dogPrefab, spawnPos, Quaternion.identity);
        activeDog = spawned.GetComponent<DogBehaviour>();

        if (Camera.main != null)
            LookDogAt(Camera.main.transform.position);

        if (dogLevel < maxLevel)
        {
            if (careButtonsGroup != null) careButtonsGroup.SetActive(true);
            RestoreDefaultInstruction();
        }

        if (FirebaseManager.Instance != null)
            FirebaseManager.Instance.AddGlobalSelection();

        UpdateHUD();
    }

    private void Update()
    {
        // Auto-hide coral feedback pill after 3 seconds (stays visible while bathing so you see bubbles left)
        if (feedbackHideTimer > 0f && !isBathing)
        {
            feedbackHideTimer -= Time.deltaTime;
            if (feedbackHideTimer <= 0f && feedbackPill != null)
                feedbackPill.SetActive(false);
        }

        if (toyPlayCooldown > 0f)
            toyPlayCooldown -= Time.deltaTime;

        if (feedCooldownTimer > 0f)
            feedCooldownTimer -= Time.deltaTime;

        // UNITY EDITOR TEST SHORTCUTS (Space = Spawn, W = Walk, T = Spawn Ball for Hufflepuff to Chase)
        if (Keyboard.current != null && FirebaseManager.Instance != null && FirebaseManager.Instance.hudPanel.activeInHierarchy)
        {
            if (!hasSpawnedDog && Keyboard.current.spaceKey.wasPressedThisFrame && Camera.main != null)
            {
                Vector3 inFront = Camera.main.transform.position + Camera.main.transform.forward * 2.0f + Vector3.down * 0.5f;
                SpawnDogAt(inFront);
            }
            else if (hasSpawnedDog && dogLevel < maxLevel)
            {
                if (Keyboard.current.wKey.wasPressedThisFrame)
                    AddXP(walkXP, "Great walk!");

                if (Keyboard.current.tKey.wasPressedThisFrame)
                    HandleEditorToyKey();
            }
        }

        if (!hasSpawnedDog || activeDog == null || dogLevel >= maxLevel) return;

        // Priority: If the toy ball is out and ready, Hufflepuff runs to it instead of following the camera
        bool shouldChaseToy = (isToyVisible || isEditorToyActive)
                              && activeToy != null
                              && activeToy.activeInHierarchy
                              && toyPlayCooldown <= 0f
                              && !isBathing
                              && !isEating
                              && !isPlayingWithToy;

        if (shouldChaseToy)
        {
            HandleChaseToy();
        }
        else
        {
            HandleDogWalking();
        }

        HandleDogBathing();
    }

    private void HandleEditorToyKey()
    {
        if (activeDog == null || Camera.main == null || isPlayingWithToy || toyPlayCooldown > 0f) return;

        StopBathingState();
        HideFoodBowl();

        // Spawn the ball on Hufflepuff's floor level to the left/right in front of the camera so he runs to it
        Transform cam = Camera.main.transform;
        Vector3 flatForward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
        Vector3 flatRight = Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized;
        if (flatForward.sqrMagnitude < 0.01f) flatForward = Vector3.forward;
        if (flatRight.sqrMagnitude < 0.01f) flatRight = Vector3.right;

        Vector3 toyPos = cam.position + flatForward * 2.1f + flatRight * (editorToySide * 0.9f);
        toyPos.y = activeDog.transform.position.y + 0.08f;

        // If Hufflepuff is already standing near that spot, toss the ball to the opposite side
        Vector3 flatToy = new Vector3(toyPos.x, activeDog.transform.position.y, toyPos.z);
        if (Vector3.Distance(activeDog.transform.position, flatToy) < 0.9f)
        {
            editorToySide = -editorToySide;
            toyPos = cam.position + flatForward * 2.1f + flatRight * (editorToySide * 0.9f);
            toyPos.y = activeDog.transform.position.y + 0.08f;
        }
        else
        {
            editorToySide = -editorToySide;
        }

        if (toyPrefab != null)
        {
            if (activeToy == null)
                activeToy = Instantiate(toyPrefab, toyPos, Quaternion.identity);
            else
            {
                activeToy.SetActive(true);
                activeToy.transform.position = toyPos;
            }
        }
        else
        {
            Debug.LogWarning("Toy Prefab is empty! Drag ToyPrefab into GameManager -> ARPetManager -> Toy Prefab.");
            return;
        }

        isEditorToyActive = true;
        hasSpottedToy = false;
        HandleToyAwareness();
    }

    // Moves Hufflepuff toward the ball until he reaches it
    private void HandleChaseToy()
    {
        Vector3 flatToyPos = new Vector3(activeToy.transform.position.x, activeDog.transform.position.y, activeToy.transform.position.z);
        float toyDist = Vector3.Distance(activeDog.transform.position, flatToyPos);

        if (toyDist > toyReachDistance)
        {
            if (activeDog.animator != null) activeDog.animator.SetBool("isWalking", true);
            activeDog.transform.LookAt(flatToyPos);
            activeDog.transform.position = Vector3.MoveTowards(activeDog.transform.position, flatToyPos, toyChaseSpeed * Time.deltaTime);
        }
        else
        {
            OnToyCardTouchedDog(activeToy.transform.position);
        }
    }

    private IEnumerator HideEditorToyAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (!isToyVisible && isEditorToyActive)
        {
            isEditorToyActive = false;
            hasSpottedToy = false;
            if (activeToy != null) activeToy.SetActive(false);
        }
    }

    private void HandleDogWalking()
    {
        if (Camera.main == null) return;

        // Stand still while bathing, eating from his bowl, or doing a playful toy hop
        if (isBathing || isEating || isPlayingWithToy)
        {
            if (activeDog.animator != null) activeDog.animator.SetBool("isWalking", false);
            return;
        }

        Transform cam = Camera.main.transform;
        Vector3 flatCamPos = new Vector3(cam.position.x, activeDog.transform.position.y, cam.position.z);
        float dist = Vector3.Distance(activeDog.transform.position, flatCamPos);

        if (dist > 1.2f)
        {
            if (activeDog.animator != null) activeDog.animator.SetBool("isWalking", true);
            activeDog.transform.LookAt(flatCamPos);
            activeDog.transform.position = Vector3.MoveTowards(activeDog.transform.position, flatCamPos, 0.8f * Time.deltaTime);

            walkTimer += Time.deltaTime;
            if (walkTimer >= 2.5f)
            {
                walkTimer = 0f;
                AddXP(walkXP, "Great walk!");
            }
        }
        else
        {
            if (activeDog.animator != null) activeDog.animator.SetBool("isWalking", false);
        }
    }

    // Interactive Bubble Swipe Bath System
    private void HandleDogBathing()
    {
        if (!isBathing) return;

        // Gently float the UI bubble sprites so they feel alive
        for (int i = 0; i < activeBubbles.Count; i++)
        {
            ActiveBubble b = activeBubbles[i];
            if (b.rect == null) continue;
            float bobY = Mathf.Sin(Time.time * 3.0f + b.phase) * 14f;
            float bobX = Mathf.Cos(Time.time * 2.0f + b.phase) * 8f;
            b.rect.anchoredPosition = b.basePos + new Vector2(bobX, bobY);
        }

        // Read finger touch (phone) OR mouse drag (Unity Editor)
        bool isPressing = false;
        Vector2 screenPos = Vector2.zero;
        float moveDelta = 0f;

        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
        {
            isPressing = true;
            screenPos = Touchscreen.current.primaryTouch.position.ReadValue();
            moveDelta = Touchscreen.current.primaryTouch.delta.ReadValue().magnitude;
        }
        else if (Pointer.current != null && Pointer.current.press.isPressed)
        {
            isPressing = true;
            screenPos = Pointer.current.position.ReadValue();
            moveDelta = Pointer.current.delta.ReadValue().magnitude;
        }

        if (!isPressing) return;

        // If UI bubbles are set up, pop any bubble the player swipes over
        if (activeBubbles.Count > 0)
        {
            if (moveDelta < 1.0f) return; // Require a real swipe motion

            Camera uiCam = (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? parentCanvas.worldCamera
                : null;

            for (int i = activeBubbles.Count - 1; i >= 0; i--)
            {
                RectTransform bubbleRect = activeBubbles[i].rect;
                if (bubbleRect != null && RectTransformUtility.RectangleContainsScreenPoint(bubbleRect, screenPos, uiCam))
                {
                    Destroy(bubbleRect.gameObject);
                    activeBubbles.RemoveAt(i);
                    PlaySFX(bubblePopSound != null ? bubblePopSound : activeDog.barkSound);

                    if (activeBubbles.Count > 0)
                    {
                        UpdateBubbleCountUI(justPopped: true);
                    }
                    else
                    {
                        FinishBath();
                        break;
                    }
                }
            }
        }
        else if (moveDelta > 8f)
        {
            // Fallback if Bubble Area / Bubble Prefab hasn't been assigned yet
            FinishBath();
        }
    }

    private void SpawnBathBubbles()
    {
        ClearBathBubbles();

        if (bubbleArea == null || bubbleUIPrefab == null) return;

        bubbleArea.gameObject.SetActive(true);
        if (parentCanvas == null) parentCanvas = bubbleArea.GetComponentInParent<Canvas>();
        Canvas.ForceUpdateCanvases();

        // Compute wide, screen-filling playable bounds (even if BubbleArea is still small in Inspector)
        RectTransform canvasRect = parentCanvas != null ? parentCanvas.GetComponent<RectTransform>() : null;
        float usableW;
        float usableH;
        float centerOffsetY = 0f;

        if (bubbleArea.rect.width >= 400f && bubbleArea.rect.height >= 400f)
        {
            usableW = bubbleArea.rect.width - 140f;
            usableH = bubbleArea.rect.height - 140f;
        }
        else if (canvasRect != null && canvasRect.rect.width > 100f)
        {
            // Spread across 78% of screen width & 52% of screen height (safe from top bar & bottom Care card)
            bubbleArea.anchoredPosition = Vector2.zero;
            usableW = canvasRect.rect.width * 0.78f;
            usableH = canvasRect.rect.height * 0.52f;
            centerOffsetY = canvasRect.rect.height * 0.03f;
        }
        else
        {
            usableW = 750f;
            usableH = 900f;
        }

        // Divide area into balanced grid zones so bubbles spread across the whole screen without clumping
        int count = Mathf.Max(1, bubblesToPop);
        int cols = (usableW >= usableH)
            ? Mathf.CeilToInt(Mathf.Sqrt(count))
            : (count <= 4 ? 2 : (count <= 8 ? 2 : 3));
        int rows = Mathf.CeilToInt((float)count / cols);

        List<int> cellIndices = new List<int>(cols * rows);
        for (int c = 0; c < cols * rows; c++)
            cellIndices.Add(c);

        // Shuffle zones so bubble layout feels fresh every bath
        for (int i = cellIndices.Count - 1; i > 0; i--)
        {
            int swap = Random.Range(0, i + 1);
            int tmp = cellIndices[i];
            cellIndices[i] = cellIndices[swap];
            cellIndices[swap] = tmp;
        }

        float cellW = usableW / cols;
        float cellH = usableH / rows;

        for (int i = 0; i < count; i++)
        {
            GameObject bObj = Instantiate(bubbleUIPrefab, bubbleArea);
            RectTransform rt = bObj.GetComponent<RectTransform>();
            if (rt == null) continue;

            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);

            int cell = cellIndices[i];
            int col = cell % cols;
            int row = cell / cols;

            float baseX = -usableW * 0.5f + cellW * (col + 0.5f);
            float baseY = -usableH * 0.5f + cellH * (row + 0.5f) + centerOffsetY;

            // Natural random offset inside each zone
            float jitterX = Random.Range(-cellW * 0.25f, cellW * 0.25f);
            float jitterY = Random.Range(-cellH * 0.25f, cellH * 0.25f);
            Vector2 pos = new Vector2(baseX + jitterX, baseY + jitterY);
            rt.anchoredPosition = pos;

            float randScale = Random.Range(0.8f, 1.25f);
            rt.localScale = new Vector3(randScale, randScale, 1f);

            activeBubbles.Add(new ActiveBubble
            {
                rect = rt,
                basePos = pos,
                phase = Random.Range(0f, Mathf.PI * 2f)
            });
        }
    }

    private void UpdateBubbleCountUI(bool justPopped)
    {
        int left = activeBubbles.Count;
        string bubbleWord = left == 1 ? "bubble" : "bubbles";

        if (bubbleCountText != null)
        {
            bubbleCountText.gameObject.SetActive(true);
            bubbleCountText.text = $"Bubbles left: {left} / {bubblesToPop}";
        }

        if (instructionText != null)
            instructionText.text = $"Swipe to pop all bubbles! ({left} {bubbleWord} left)";

        string msg = justPopped
            ? (left == 1 ? "Pop! 1 bubble left — almost done!" : $"Pop! {left} / {bubblesToPop} bubbles left!")
            : $"Swipe {left} bubbles to wash {dogName}!";
        ShowFeedback(msg);
    }

    private void ClearBathBubbles()
    {
        for (int i = 0; i < activeBubbles.Count; i++)
        {
            if (activeBubbles[i].rect != null)
                Destroy(activeBubbles[i].rect.gameObject);
        }
        activeBubbles.Clear();

        if (bubbleArea != null)
            bubbleArea.gameObject.SetActive(false);

        if (bubbleCountText != null)
            bubbleCountText.gameObject.SetActive(false);
    }

    private void FinishBath()
    {
        StopBathingState();
        if (activeDog.heartParticles != null) activeDog.heartParticles.Play();
        PlaySFX(activeDog.barkSound);
        AddXP(bathXP, "Squeaky clean!");
    }

    private void StopBathingState()
    {
        bool wasBathing = isBathing;
        isBathing = false;
        ClearBathBubbles();
        if (activeDog != null)
        {
            if (activeDog.animator != null) activeDog.animator.SetBool("isBathing", false);
            if (activeDog.bubbleParticles != null) activeDog.bubbleParticles.Stop();
        }
        if (wasBathing && hasSpawnedDog && dogLevel < maxLevel)
            RestoreDefaultInstruction();
    }

    private void RestoreDefaultInstruction()
    {
        if (instructionText != null)
            instructionText.text = $"{dogName} is here! Walk, play with a toy, feed, or bathe to reach Level {maxLevel}.";
    }

    // Hook to Feed button
    public void FeedDog()
    {
        if (activeDog == null || dogLevel >= maxLevel) return;

        if (feedCooldownTimer > 0f)
        {
            ShowFeedback($"{dogName} is still chewing!");
            return;
        }

        feedCooldownTimer = feedCooldown;
        isEating = true;
        StopBathingState();

        if (activeDog.animator != null)
        {
            activeDog.animator.SetBool("isWalking", false);
            activeDog.animator.SetTrigger("doEat");
        }

        SpawnFoodBowlInFrontOfDog();

        if (activeDog.heartParticles != null) activeDog.heartParticles.Play();
        PlaySFX(activeDog.barkSound);
        AddXP(feedXP, "Yum!");
    }

    // Triggered when Hufflepuff reaches the ball or touches its collider
    public void OnToyCardTouchedDog(Vector3 toyPos)
    {
        if (activeDog == null || toyPlayCooldown > 0f || dogLevel >= maxLevel) return;

        toyPlayCooldown = 4.0f;
        StopBathingState();
        HideFoodBowl();
        if (activeDog.animator != null) activeDog.animator.SetBool("isWalking", false);
        LookDogAt(toyPos);
        if (activeDog.heartParticles != null) activeDog.heartParticles.Play();
        PlaySFX(activeDog.barkSound);
        StartCoroutine(PlayfulHopRoutine());
        AddXP(toyXP, "Playtime!");

        if (isEditorToyActive)
            StartCoroutine(HideEditorToyAfterDelay(1.5f));
    }

    // Makes Hufflepuff do 2 excited little hops when playing with his toy
    private IEnumerator PlayfulHopRoutine()
    {
        if (activeDog == null) yield break;
        isPlayingWithToy = true;

        float floorY = activeDog.transform.position.y;
        float duration = 0.7f;
        float elapsed = 0f;

        while (elapsed < duration && activeDog != null)
        {
            elapsed += Time.deltaTime;
            float hop = Mathf.Abs(Mathf.Sin((elapsed / duration) * Mathf.PI * 2f)) * 0.14f;
            Vector3 p = activeDog.transform.position;
            activeDog.transform.position = new Vector3(p.x, floorY + hop, p.z);
            yield return null;
        }

        if (activeDog != null)
        {
            Vector3 p = activeDog.transform.position;
            activeDog.transform.position = new Vector3(p.x, floorY, p.z);
        }

        isPlayingWithToy = false;
    }

    // Hook to Bathe button
    public void StartBath()
    {
        if (activeDog == null || dogLevel >= maxLevel) return;

        // If already bathing, remind the player instead of resetting their popped bubbles
        if (isBathing && activeBubbles.Count > 0)
        {
            UpdateBubbleCountUI(justPopped: false);
            return;
        }

        HideFoodBowl();
        isBathing = true;
        if (activeDog.animator != null)
        {
            activeDog.animator.SetBool("isWalking", false);
            activeDog.animator.SetBool("isBathing", true);
        }
        if (activeDog.bubbleParticles != null) activeDog.bubbleParticles.Play();

        SpawnBathBubbles();
        if (activeBubbles.Count > 0)
            UpdateBubbleCountUI(justPopped: false);
        else
            ShowFeedback($"Swipe across screen to scrub {dogName}!");
    }

    private void AddXP(int baseAmount, string actionLabel)
    {
        if (dogLevel >= maxLevel) return;

        int multiplier = (FirebaseManager.Instance != null && FirebaseManager.Instance.isDoubleXPActive) ? 2 : 1;
        int gained = baseAmount * multiplier;
        currentXP += gained;

        string boostTag = multiplier == 2 ? " (2X)" : "";
        ShowFeedback($"{actionLabel} +{gained} XP{boostTag}");

        bool leveledUp = false;
        while (currentXP >= xpPerLevel && dogLevel < maxLevel)
        {
            currentXP -= xpPerLevel;
            dogLevel++;
            leveledUp = true;
        }

        if (leveledUp)
        {
            PlaySFX(activeDog.levelUpSound);

            if (FirebaseManager.Instance != null)
                FirebaseManager.Instance.SaveDogLevel(dogLevel);

            if (dogLevel >= maxLevel)
            {
                currentXP = xpPerLevel; // Fill bar to 100% on Graduation
                StopBathingState();
                HideFoodBowl();
                if (activeDog != null && activeDog.animator != null)
                    activeDog.animator.SetBool("isWalking", false);

                if (graduationPanel != null) graduationPanel.SetActive(true);
                if (careButtonsGroup != null) careButtonsGroup.SetActive(false);
                if (instructionText != null)
                    instructionText.text = $"Graduated! {dogName} reached Level {maxLevel}!";
            }
        }

        // Save this player's personal Level & XP to Firebase every time XP updates
        if (FirebaseManager.Instance != null)
            FirebaseManager.Instance.SaveUserProgress(dogLevel, currentXP);

        UpdateHUD();
    }

    private void LookDogAt(Vector3 targetPos)
    {
        if (activeDog == null) return;
        Vector3 flatTarget = new Vector3(targetPos.x, activeDog.transform.position.y, targetPos.z);
        activeDog.transform.LookAt(flatTarget);
    }

    private void PlaySFX(AudioClip clip)
    {
        if (activeDog != null && activeDog.audioSource != null && clip != null)
            activeDog.audioSource.PlayOneShot(clip);
    }

    public void ShowFeedback(string msg)
    {
        if (feedbackPill != null) feedbackPill.SetActive(true);
        if (feedbackText != null) feedbackText.text = msg;
        feedbackHideTimer = 3.0f;
    }

    private void UpdateHUD()
    {
        if (levelText != null) levelText.text = $"Level {dogLevel}";
        if (xpText != null) xpText.text = $"{currentXP} / {xpPerLevel} XP";
        if (xpSlider != null) xpSlider.value = (float)currentXP / xpPerLevel;
    }

    // Hook to Play again / Submit pledge button on GraduationPanel
    public void SubmitPledgeAndRestart()
    {
        StopAllCoroutines();
        hideBowlCoroutine = null;
        isPlayingWithToy = false;

        if (pledgeInput != null && FirebaseManager.Instance != null)
        {
            FirebaseManager.Instance.SavePledge(pledgeInput.text);
            FirebaseManager.Instance.SaveUserProgress(1, 0); // Reset cloud save for next playthrough
            pledgeInput.text = "";
        }

        if (activeDog != null) Destroy(activeDog.gameObject);
        HideToy();
        HideFoodBowl();
        ResetExperienceUI();

        if (FirebaseManager.Instance != null)
        {
            FirebaseManager.Instance.hudPanel.SetActive(false);
            FirebaseManager.Instance.startPanel.SetActive(true);
        }
    }

    private void ResetExperienceUI()
    {
        hasSpawnedDog = false;
        hasSpottedToy = false;
        isToyVisible = false;
        isEditorToyActive = false;
        isPlayingWithToy = false;
        isEating = false;
        toyPlayCooldown = 0f;
        feedCooldownTimer = 0f;
        dogLevel = 1;
        currentXP = 0;
        StopBathingState();
        HideFoodBowl();

        if (careButtonsGroup != null) careButtonsGroup.SetActive(false);
        if (graduationPanel != null) graduationPanel.SetActive(false);
        if (feedbackPill != null) feedbackPill.SetActive(false);
        if (instructionText != null)
            instructionText.text = $"Place the Dog House Brochure on the floor and scan it to meet {dogName}!";

        UpdateHUD();
    }
}