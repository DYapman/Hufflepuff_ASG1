/*
 * Hufflepuff
 * Darryl Yap & Raenyssa Lim Wan Rui
 * DDA x ITD ASG1
 *
 * ARPetManager.cs
 */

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
    public GameObject foodBowlPrefab;

    [Header("Food Bowl Settings (Tweak Position Here!)")]
    public float bowlForwardOffset = 0.45f;
    public float bowlHeightOffset = 0.0f;
    public float bowlShowDuration = 2.8f;

    [Header("Leveling & Pacing (Tweak Anytime in Inspector!)")]
    public int maxLevel = 5;
    public int xpPerLevel = 60;
    public int feedXP = 10;
    public int bathXP = 15;
    public int toyXP = 15;
    public int walkXP = 5;
    public float feedCooldown = 2.8f;

    [Header("Toy Chase Settings")]
    public float toyChaseSpeed = 1.0f;
    public float toyReachDistance = 0.35f;

    [Header("HUDPanel UI")]
    public TextMeshProUGUI levelText;
    public TextMeshProUGUI xpText;
    public Slider xpSlider;
    public TextMeshProUGUI instructionText;
    public GameObject feedbackPill;
    public TextMeshProUGUI feedbackText;
    public GameObject careButtonsGroup;

    [Header("Bath Swipe Bubbles UI")]
    public RectTransform bubbleArea;
    public GameObject bubbleUIPrefab;
    public TextMeshProUGUI bubbleCountText;
    public int bubblesToPop = 6;
    public AudioClip bubblePopSound;

    [Header("GraduationPanel UI")]
    public GameObject graduationPanel;
    public TMP_InputField pledgeInput;

    private DogBehaviour dog;
    private GameObject toy;
    private GameObject bowl;

    private bool dogSpawned = false;
    private bool spottedToy = false;
    private bool toyVisible = false;
    private bool editorToy = false;
    private bool playing = false;
    private bool eating = false;
    private bool bathing = false;

    private float toyCooldown = 0f;
    private float eatCooldown = 0f;
    private float toySide = 1f;
    private float walkTimer = 0f;
    private float feedbackTimer = 0f;
    private int level = 1;
    private int xp = 0;

    private Coroutine bowlTimer;

    private List<RectTransform> bubbleRects = new List<RectTransform>();
    private List<Vector2> bubblePositions = new List<Vector2>();
    private List<float> bubblePhases = new List<float>();
    private Canvas uiCanvas;

    private void Awake()
    {
        // Runs when the scene loads, FirebaseManager and DogBehaviour find this through Instance
        Instance = this;
    }

    private void OnEnable()
    {
        // Runs when this object activates, subscribes to AR Foundation's tracked image event
        if (trackedImageManager != null)
        {
            trackedImageManager.trackablesChanged.AddListener(OnImagesChanged);
        }
    }

    private void OnDisable()
    {
        // Runs when disabled, unsubscribes so AR Foundation doesn't keep notifying an inactive script
        if (trackedImageManager != null)
        {
            trackedImageManager.trackablesChanged.RemoveListener(OnImagesChanged);
        }
    }

    private void Start()
    {
        // Runs once before the first frame, caches the parent Canvas for bubble screen bounds and resets the UI
        if (bubbleArea != null)
        {
            uiCanvas = bubbleArea.GetComponentInParent<Canvas>();
        }

        ResetGame();
    }

    private void Update()
    {
        // Runs every frame to tick timers, check editor keys, move the dog and handle bath swiping
        UpdateTimers();
        CheckEditorKeys();

        if (!dogSpawned || dog == null || level >= maxLevel)
        {
            // nothing to move or bathe until the dog is in the scene and below max level
            return;
        }

        UpdateMovement();

        if (bathing)
        {
            UpdateBath();
        }
    }

    /// <summary>
    /// Called by FirebaseManager after sign-in to restore saved level, XP and graduation UI
    /// </summary>
    public void ApplyLoadedProgress(int savedLevel, int savedXP, bool showWelcomeBack)
    {
        // Clamps saved values into the current range, opens graduation if maxed out, then refreshes the HUD
        level = Mathf.Clamp(savedLevel, 1, maxLevel);
        xp = Mathf.Clamp(savedXP, 0, xpPerLevel);

        if (level >= maxLevel)
        {
            // account already hit max level, fill the XP bar and show GraduationPanel
            xp = xpPerLevel;

            if (graduationPanel != null)
            {
                graduationPanel.SetActive(true);
            }

            if (careButtonsGroup != null)
            {
                careButtonsGroup.SetActive(false);
            }

            if (instructionText != null)
            {
                instructionText.text = "Graduated! " + dogName + " reached Level " + maxLevel + "!";
            }
        }
        else
        {
            if (graduationPanel != null)
            {
                graduationPanel.SetActive(false);
            }

            if (showWelcomeBack)
            {
                ShowFeedback("Welcome back! Level " + level + " (" + xp + "/" + xpPerLevel + " XP)");
            }
        }

        UpdateHUD();
    }

    /// <summary>
    /// Feeds the dog, places the bowl in front of him and awards feeding XP, skips during chew cooldown
    /// </summary>
    public void FeedDog()
    {
        // Stops bathing, triggers the eat animation, places the bowl on the floor, plays feedback and adds XP
        if (dog == null || level >= maxLevel)
        {
            // no dog spawned yet or already graduated
            return;
        }

        if (eatCooldown > 0f)
        {
            // still chewing from the previous feed
            ShowFeedback(dogName + " is still chewing!");
            return;
        }

        eatCooldown = feedCooldown;
        eating = true;
        StopBath();

        if (dog.animator != null)
        {
            dog.animator.SetBool("isWalking", false);
            dog.animator.SetTrigger("doEat");
        }

        // project the dog's forward vector onto the horizontal plane so the bowl spawns flat in front of him
        if (foodBowlPrefab != null)
        {
            Vector3 flatForward = Vector3.ProjectOnPlane(dog.transform.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.01f)
            {
                flatForward = Vector3.forward;
            }

            Vector3 bowlPos = dog.transform.position + flatForward * bowlForwardOffset + Vector3.up * bowlHeightOffset;
            Quaternion bowlRot = Quaternion.Euler(0f, dog.transform.eulerAngles.y, 0f);

            if (bowl == null)
            {
                bowl = Instantiate(foodBowlPrefab, bowlPos, bowlRot);
            }
            else
            {
                bowl.SetActive(true);
                bowl.transform.SetPositionAndRotation(bowlPos, bowlRot);
            }

            // restart the hide timer if he gets fed again before the last bowl hides
            if (bowlTimer != null)
            {
                StopCoroutine(bowlTimer);
            }

            bowlTimer = StartCoroutine(HideBowlLater(bowlShowDuration));
        }

        // hearts + bark
        if (dog.heartParticles != null)
        {
            dog.heartParticles.Play();
        }

        PlaySound(dog.barkSound);
        AddXP(feedXP, "Yum!");
    }

    /// <summary>
    /// Triggered by DogBehaviour on collision or by chase logic when the dog reaches the ball
    /// </summary>
    public void OnToyCardTouchedDog(Vector3 toyPos)
    {
        // Stops other actions, faces the toy, plays hearts, bark and hops, then gives playtime XP
        if (dog == null || toyCooldown > 0f || level >= maxLevel)
        {
            // no dog, still on playtime cooldown, or already graduated
            return;
        }

        toyCooldown = 4.0f;
        StopBath();
        HideBowl();

        if (dog.animator != null)
        {
            dog.animator.SetBool("isWalking", false);
        }

        Vector3 flatTarget = new Vector3(toyPos.x, dog.transform.position.y, toyPos.z);
        dog.transform.LookAt(flatTarget);

        // hearts + bark + hops
        if (dog.heartParticles != null)
        {
            dog.heartParticles.Play();
        }

        PlaySound(dog.barkSound);
        StartCoroutine(HopRoutine());
        AddXP(toyXP, "Playtime!");

        // editor test ball isn't driven by an AR marker, so hide it after a short delay
        if (editorToy)
        {
            StartCoroutine(HideEditorToyLater(1.5f));
        }
    }

    /// <summary>
    /// Opens the swipe-to-pop bubble bath, or reminds the player of the remaining count mid-bath
    /// </summary>
    public void StartBath()
    {
        // Starts the shower animation and 3D bubbles, lays out UI bubbles, then shows the swipe prompt
        if (dog == null || level >= maxLevel)
        {
            // no dog spawned yet or already graduated
            return;
        }

        if (bathing && bubbleRects.Count > 0)
        {
            // already mid-bath, refresh the count instead of respawning popped bubbles
            UpdateBubbleText(false);
            return;
        }

        HideBowl();
        bathing = true;

        if (dog.animator != null)
        {
            dog.animator.SetBool("isWalking", false);
            dog.animator.SetBool("isBathing", true);
        }

        if (dog.bubbleParticles != null)
        {
            dog.bubbleParticles.Play();
        }

        SpawnBubbles();

        if (bubbleRects.Count > 0)
        {
            UpdateBubbleText(false);
        }
        else
        {
            ShowFeedback("Swipe across screen to scrub " + dogName + "!");
        }
    }

    /// <summary>
    /// Shows msg in the coral pill for 3 seconds, most care actions call this
    /// </summary>
    public void ShowFeedback(string msg)
    {
        if (feedbackPill != null)
        {
            feedbackPill.SetActive(true);
        }

        if (feedbackText != null)
        {
            feedbackText.text = msg;
        }

        feedbackTimer = 3.0f;
    }

    /// <summary>
    /// Saves the graduation pledge, resets cloud progress and returns to StartPanel
    /// </summary>
    public void SubmitPledgeAndRestart()
    {
        // Cancels coroutines, saves the pledge, resets cloud and local state, then switches back to StartPanel
        // stop running timers like bowl hide or hops before clearing the scene
        StopAllCoroutines();
        bowlTimer = null;
        playing = false;

        if (pledgeInput != null && FirebaseManager.Instance != null)
        {
            FirebaseManager.Instance.SavePledge(pledgeInput.text);
            FirebaseManager.Instance.SaveUserProgress(1, 0);
            pledgeInput.text = "";
        }

        if (dog != null)
        {
            Destroy(dog.gameObject);
        }

        HideToy();
        HideBowl();
        ResetGame();

        if (FirebaseManager.Instance != null)
        {
            FirebaseManager.Instance.hudPanel.SetActive(false);
            FirebaseManager.Instance.startPanel.SetActive(true);
        }
    }

    private void OnImagesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> args)
    {
        // AR Foundation fires this whenever tracked images are added, updated or removed
        if (FirebaseManager.Instance != null && !FirebaseManager.Instance.hudPanel.activeInHierarchy)
        {
            // ignore scans while StartPanel is still covering the HUD
            return;
        }

        foreach (ARTrackedImage img in args.added)
        {
            UpdateImage(img);
        }

        foreach (ARTrackedImage img in args.updated)
        {
            UpdateImage(img);
        }

        foreach (KeyValuePair<TrackableId, ARTrackedImage> kvp in args.removed)
        {
            if (kvp.Value != null)
            {
                string removedName = kvp.Value.referenceImage.name;
                if (removedName == "Toy_Card" || removedName == "Treat_Card")
                {
                    HideToy();
                }
            }
        }
    }

    private void UpdateImage(ARTrackedImage img)
    {
        // Spawns the dog once from Brochure_Card, or updates the 3D toy and triggers awareness on Toy_Card
        string cardName = img.referenceImage.name;

        // TrackingState.Tracking means AR Foundation has an active live pose for this marker
        if (cardName == "Brochure_Card" && img.trackingState == TrackingState.Tracking && !dogSpawned)
        {
            SpawnDog(img.transform.position);
        }

        if ((cardName != "Toy_Card" && cardName != "Treat_Card") || toyPrefab == null)
        {
            // not a toy card, or no toy prefab assigned
            return;
        }

        if (img.trackingState != TrackingState.Tracking)
        {
            // tracking dropped to Limited or None, hide the toy until the card is tracked cleanly again
            HideToy();
            return;
        }

        if (toy == null)
        {
            toy = Instantiate(toyPrefab, img.transform.position, img.transform.rotation);
        }
        else
        {
            toy.SetActive(true);
            toy.transform.SetPositionAndRotation(img.transform.position, img.transform.rotation);
        }

        // toyVisible tells UpdateMovement that a real AR toy card is active
        toyVisible = true;
        editorToy = false;

        // spottedToy is set here and cleared in HideToy so he only reacts the first time the card enters view
        if (dogSpawned && dog != null && !spottedToy && level < maxLevel)
        {
            spottedToy = true;
            StopBath();
            HideBowl();

            Vector3 flatTarget = new Vector3(toy.transform.position.x, dog.transform.position.y, toy.transform.position.z);
            dog.transform.LookAt(flatTarget);
            PlaySound(dog.barkSound);
            ShowFeedback(dogName + " spotted the ball! Here he comes!");
        }
    }

    private void SpawnDog(Vector3 spawnPos)
    {
        // Spawns the dog unparented in world space, faces the camera, unlocks care buttons and logs the session
        dogSpawned = true;
        GameObject spawned = Instantiate(dogPrefab, spawnPos, Quaternion.identity);
        dog = spawned.GetComponent<DogBehaviour>();

        if (Camera.main != null && dog != null)
        {
            Vector3 flatCam = new Vector3(Camera.main.transform.position.x, dog.transform.position.y, Camera.main.transform.position.z);
            dog.transform.LookAt(flatCam);
        }

        if (level < maxLevel)
        {
            if (careButtonsGroup != null)
            {
                careButtonsGroup.SetActive(true);
            }

            if (instructionText != null)
            {
                instructionText.text = dogName + " is here! Walk, play with a toy, feed, or bathe to reach Level " + maxLevel + ".";
            }
        }

        if (FirebaseManager.Instance != null)
        {
            FirebaseManager.Instance.AddGlobalSelection();
        }

        UpdateHUD();
    }

    private void UpdateTimers()
    {
        // bathing keeps the pill on screen so the remaining bubble count stays visible
        if (feedbackTimer > 0f && !bathing)
        {
            feedbackTimer -= Time.deltaTime;
            if (feedbackTimer <= 0f && feedbackPill != null)
            {
                feedbackPill.SetActive(false);
            }
        }

        if (toyCooldown > 0f)
        {
            toyCooldown -= Time.deltaTime;
        }

        if (eatCooldown > 0f)
        {
            eatCooldown -= Time.deltaTime;
        }
    }

    /// <summary>
    /// Space, W and T keyboard shortcuts for testing in the Editor without AR markers
    /// </summary>
    private void CheckEditorKeys()
    {
        // Reads the Input System keyboard once HUDPanel is open so interactions can be tested without a phone
        if (Keyboard.current == null || FirebaseManager.Instance == null || !FirebaseManager.Instance.hudPanel.activeInHierarchy)
        {
            // no keyboard present or still on StartPanel
            return;
        }

        if (!dogSpawned)
        {
            // Space spawns the dog 2m ahead of the editor camera
            if (Keyboard.current.spaceKey.wasPressedThisFrame && Camera.main != null)
            {
                Vector3 inFront = Camera.main.transform.position + Camera.main.transform.forward * 2.0f + Vector3.down * 0.5f;
                SpawnDog(inFront);
            }

            return;
        }

        if (level >= maxLevel)
        {
            // stop care shortcuts after graduation
            return;
        }

        if (Keyboard.current.wKey.wasPressedThisFrame)
        {
            AddXP(walkXP, "Great walk!");
        }

        if (Keyboard.current.tKey.wasPressedThisFrame)
        {
            SpawnEditorToy();
        }
    }

    private void SpawnEditorToy()
    {
        // Projects camera axes onto the floor, flips left and right using toySide, then spawns the test ball
        if (dog == null || Camera.main == null || playing || toyCooldown > 0f)
        {
            // skip if no dog, no camera, mid-hop or still on toy cooldown
            return;
        }

        StopBath();
        HideBowl();

        // flatten camera forward and right onto the floor so the ball stays level with the dog
        Transform cam = Camera.main.transform;
        Vector3 flatForward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
        Vector3 flatRight = Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized;

        if (flatForward.sqrMagnitude < 0.01f)
        {
            flatForward = Vector3.forward;
        }

        if (flatRight.sqrMagnitude < 0.01f)
        {
            flatRight = Vector3.right;
        }

        Vector3 toyPos = cam.position + flatForward * 2.1f + flatRight * (toySide * 0.9f);
        toyPos.y = dog.transform.position.y + 0.08f;

        // if he is already near that side, swap toySide right away so he has distance to run
        Vector3 flatToy = new Vector3(toyPos.x, dog.transform.position.y, toyPos.z);
        if (Vector3.Distance(dog.transform.position, flatToy) < 0.9f)
        {
            toySide = -toySide;
            toyPos = cam.position + flatForward * 2.1f + flatRight * (toySide * 0.9f);
            toyPos.y = dog.transform.position.y + 0.08f;
        }
        else
        {
            toySide = -toySide;
        }

        if (toyPrefab == null)
        {
            Debug.LogWarning("Toy Prefab is empty! Drag ToyPrefab into GameManager -> ARPetManager -> Toy Prefab.");
            return;
        }

        if (toy == null)
        {
            toy = Instantiate(toyPrefab, toyPos, Quaternion.identity);
        }
        else
        {
            toy.SetActive(true);
            toy.transform.position = toyPos;
        }

        // editorToy tells UpdateMovement to chase this ball and OnToyCardTouchedDog to hide it after play
        editorToy = true;
        spottedToy = true;

        Vector3 flatLook = new Vector3(toy.transform.position.x, dog.transform.position.y, toy.transform.position.z);
        dog.transform.LookAt(flatLook);
        PlaySound(dog.barkSound);
        ShowFeedback(dogName + " spotted the ball! Here he comes!");
    }

    private void UpdateMovement()
    {
        // Chases the active toy ball first, otherwise follows the camera when the player moves away
        // toyVisible is set by AR tracking and editorToy by the T key, both pause while bathing, eating or hopping
        bool shouldChaseToy = (toyVisible || editorToy)
            && toy != null
            && toy.activeInHierarchy
            && toyCooldown <= 0f
            && !bathing
            && !eating
            && !playing;

        if (shouldChaseToy)
        {
            Vector3 flatToyPos = new Vector3(toy.transform.position.x, dog.transform.position.y, toy.transform.position.z);
            float toyDist = Vector3.Distance(dog.transform.position, flatToyPos);

            if (toyDist > toyReachDistance)
            {
                if (dog.animator != null)
                {
                    dog.animator.SetBool("isWalking", true);
                }

                dog.transform.LookAt(flatToyPos);
                dog.transform.position = Vector3.MoveTowards(dog.transform.position, flatToyPos, toyChaseSpeed * Time.deltaTime);
            }
            else
            {
                OnToyCardTouchedDog(toy.transform.position);
            }

            return;
        }

        if (Camera.main == null)
        {
            // no active camera to follow
            return;
        }

        if (bathing || eating || playing)
        {
            // stay planted while another action animation is running
            if (dog.animator != null)
            {
                dog.animator.SetBool("isWalking", false);
            }

            return;
        }

        Transform cam = Camera.main.transform;
        Vector3 flatCamPos = new Vector3(cam.position.x, dog.transform.position.y, cam.position.z);
        float dist = Vector3.Distance(dog.transform.position, flatCamPos);

        if (dist > 1.2f)
        {
            if (dog.animator != null)
            {
                dog.animator.SetBool("isWalking", true);
            }

            dog.transform.LookAt(flatCamPos);
            dog.transform.position = Vector3.MoveTowards(dog.transform.position, flatCamPos, 0.8f * Time.deltaTime);

            // award walk XP at a steady interval while he trots after the player
            walkTimer += Time.deltaTime;
            if (walkTimer >= 2.5f)
            {
                walkTimer = 0f;
                AddXP(walkXP, "Great walk!");
            }
        }
        else
        {
            if (dog.animator != null)
            {
                dog.animator.SetBool("isWalking", false);
            }
        }
    }

    private void UpdateBath()
    {
        // Floats the UI bubbles, reads touch or pointer drag, and pops whichever bubble the swipe hits
        // sine and cosine bobbing around each bubble's starting anchoredPosition
        for (int i = 0; i < bubbleRects.Count; i++)
        {
            if (bubbleRects[i] != null)
            {
                float bobY = Mathf.Sin(Time.time * 3.0f + bubblePhases[i]) * 14f;
                float bobX = Mathf.Cos(Time.time * 2.0f + bubblePhases[i]) * 8f;
                bubbleRects[i].anchoredPosition = bubblePositions[i] + new Vector2(bobX, bobY);
            }
        }

        // read mobile Touchscreen first, then fall back to Pointer so mouse drag works in the Editor
        bool pressing = false;
        Vector2 screenPos = Vector2.zero;
        float moveDelta = 0f;

        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
        {
            pressing = true;
            screenPos = Touchscreen.current.primaryTouch.position.ReadValue();
            moveDelta = Touchscreen.current.primaryTouch.delta.ReadValue().magnitude;
        }
        else if (Pointer.current != null && Pointer.current.press.isPressed)
        {
            pressing = true;
            screenPos = Pointer.current.position.ReadValue();
            moveDelta = Pointer.current.delta.ReadValue().magnitude;
        }

        if (!pressing)
        {
            // nothing pressed this frame
            return;
        }

        if (bubbleRects.Count == 0)
        {
            // fallback when no bubble prefab is assigned, a fast swipe finishes the bath
            if (moveDelta > 8f)
            {
                StopBath();

                if (dog.heartParticles != null)
                {
                    dog.heartParticles.Play();
                }

                PlaySound(dog.barkSound);
                AddXP(bathXP, "Squeaky clean!");
            }

            return;
        }

        if (moveDelta < 1.0f)
        {
            // ignore stationary holds so only an actual swipe pops bubbles
            return;
        }

        // ScreenSpaceOverlay canvases take null for the camera argument in RectangleContainsScreenPoint
        Camera uiCam = uiCanvas != null && uiCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? uiCanvas.worldCamera : null;

        // loop backwards so removing a popped bubble doesn't shift the remaining indexes
        for (int i = bubbleRects.Count - 1; i >= 0; i--)
        {
            RectTransform rect = bubbleRects[i];
            if (rect == null || !RectTransformUtility.RectangleContainsScreenPoint(rect, screenPos, uiCam))
            {
                continue;
            }

            Destroy(rect.gameObject);
            bubbleRects.RemoveAt(i);
            bubblePositions.RemoveAt(i);
            bubblePhases.RemoveAt(i);

            AudioClip popClip = bubblePopSound != null ? bubblePopSound : dog.barkSound;
            PlaySound(popClip);

            if (bubbleRects.Count > 0)
            {
                UpdateBubbleText(true);
            }
            else
            {
                StopBath();

                if (dog.heartParticles != null)
                {
                    dog.heartParticles.Play();
                }

                PlaySound(dog.barkSound);
                AddXP(bathXP, "Squeaky clean!");
            }
        }
    }

    /// <summary>
    /// Lays out bath bubbles on a shuffled grid so they spread across the screen
    /// </summary>
    private void SpawnBubbles()
    {
        // Destroys old bubbles, works out usable screen bounds, shuffles a grid and spawns one bubble per cell
        for (int i = 0; i < bubbleRects.Count; i++)
        {
            if (bubbleRects[i] != null)
            {
                Destroy(bubbleRects[i].gameObject);
            }
        }

        bubbleRects.Clear();
        bubblePositions.Clear();
        bubblePhases.Clear();

        if (bubbleArea == null || bubbleUIPrefab == null)
        {
            // UI bubble references aren't assigned, UpdateBath will use the swipe fallback
            return;
        }

        bubbleArea.gameObject.SetActive(true);

        if (uiCanvas == null)
        {
            uiCanvas = bubbleArea.GetComponentInParent<Canvas>();
        }

        // force a Unity layout pass before reading rect width and height on the first bath
        Canvas.ForceUpdateCanvases();

        RectTransform canvasRect = uiCanvas != null ? uiCanvas.GetComponent<RectTransform>() : null;

        // use bubbleArea if it's sized big enough, otherwise fall back to a middle band of the canvas
        float usableW = 750f;
        float usableH = 900f;
        float centerOffsetY = 0f;

        if (bubbleArea.rect.width >= 400f && bubbleArea.rect.height >= 400f)
        {
            usableW = bubbleArea.rect.width - 140f;
            usableH = bubbleArea.rect.height - 140f;
        }
        else if (canvasRect != null && canvasRect.rect.width > 100f)
        {
            bubbleArea.anchoredPosition = Vector2.zero;
            usableW = canvasRect.rect.width * 0.78f;
            usableH = canvasRect.rect.height * 0.52f;
            centerOffsetY = canvasRect.rect.height * 0.03f;
        }

        int count = Mathf.Max(1, bubblesToPop);
        int cols = usableW >= usableH ? Mathf.CeilToInt(Mathf.Sqrt(count)) : (count > 8 ? 3 : 2);
        int rows = Mathf.CeilToInt((float)count / cols);

        List<int> cellIndices = new List<int>(cols * rows);
        for (int c = 0; c < cols * rows; c++)
        {
            cellIndices.Add(c);
        }

        // shuffle the grid cells so each bath gets a different layout
        for (int i = cellIndices.Count - 1; i > 0; i--)
        {
            int swap = Random.Range(0, i + 1);
            int tmp = cellIndices[i];
            cellIndices[i] = cellIndices[swap];
            cellIndices[swap] = tmp;
        }

        float cellW = usableW / cols;
        float cellH = usableH / rows;

        // spawn one bubble per cell with a small random offset and scale
        for (int i = 0; i < count; i++)
        {
            GameObject bubbleObj = Instantiate(bubbleUIPrefab, bubbleArea);
            RectTransform rt = bubbleObj.GetComponent<RectTransform>();
            if (rt == null)
            {
                continue;
            }

            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);

            int cell = cellIndices[i];
            int col = cell % cols;
            int row = cell / cols;

            float baseX = -usableW * 0.5f + cellW * (col + 0.5f);
            float baseY = -usableH * 0.5f + cellH * (row + 0.5f) + centerOffsetY;

            float jitterX = Random.Range(-cellW * 0.25f, cellW * 0.25f);
            float jitterY = Random.Range(-cellH * 0.25f, cellH * 0.25f);
            Vector2 pos = new Vector2(baseX + jitterX, baseY + jitterY);
            rt.anchoredPosition = pos;

            float randScale = Random.Range(0.8f, 1.25f);
            rt.localScale = new Vector3(randScale, randScale, 1f);

            bubbleRects.Add(rt);
            bubblePositions.Add(pos);
            bubblePhases.Add(Random.Range(0f, Mathf.PI * 2f));
        }
    }

    /// <summary>
    /// Refreshes the remaining bubble count across the counter, instruction text and pill
    /// </summary>
    /// <param name="popped">true right after a pop, false on bath start or reminder</param>
    private void UpdateBubbleText(bool popped)
    {
        int left = bubbleRects.Count;
        string bubbleWord = left == 1 ? "bubble" : "bubbles";

        if (bubbleCountText != null)
        {
            bubbleCountText.gameObject.SetActive(true);
            bubbleCountText.text = "Bubbles left: " + left + " / " + bubblesToPop;
        }

        if (instructionText != null)
        {
            instructionText.text = "Swipe to pop all bubbles! (" + left + " " + bubbleWord + " left)";
        }

        if (popped)
        {
            string msg = left == 1
                ? "Pop! 1 bubble left - almost done!"
                : "Pop! " + left + " / " + bubblesToPop + " bubbles left!";
            ShowFeedback(msg);
        }
        else
        {
            ShowFeedback("Swipe " + left + " bubbles to wash " + dogName + "!");
        }
    }

    private void AddXP(int baseAmount, string actionLabel)
    {
        // Applies any active 2X boost, carries leftover XP across level-ups, checks graduation, then saves and updates the HUD
        if (level >= maxLevel)
        {
            // already graduated
            return;
        }

        int multiplier = FirebaseManager.Instance != null && FirebaseManager.Instance.isDoubleXPActive ? 2 : 1;
        int gained = baseAmount * multiplier;
        xp += gained;

        string boostTag = multiplier == 2 ? " (2X)" : "";
        ShowFeedback(actionLabel + " +" + gained + " XP" + boostTag);

        // while loop carries extra XP into the next level if a single action overflows xpPerLevel
        bool leveledUp = false;
        while (xp >= xpPerLevel && level < maxLevel)
        {
            xp -= xpPerLevel;
            level++;
            leveledUp = true;
        }

        if (leveledUp)
        {
            PlaySound(dog != null ? dog.levelUpSound : null);

            if (FirebaseManager.Instance != null)
            {
                FirebaseManager.Instance.SaveDogLevel(level);
            }

            if (level >= maxLevel)
            {
                // max level reached, stop active actions and open GraduationPanel
                xp = xpPerLevel;
                StopBath();
                HideBowl();

                if (dog != null && dog.animator != null)
                {
                    dog.animator.SetBool("isWalking", false);
                }

                if (graduationPanel != null)
                {
                    graduationPanel.SetActive(true);
                }

                if (careButtonsGroup != null)
                {
                    careButtonsGroup.SetActive(false);
                }

                if (instructionText != null)
                {
                    instructionText.text = "Graduated! " + dogName + " reached Level " + maxLevel + "!";
                }
            }
        }

        if (FirebaseManager.Instance != null)
        {
            FirebaseManager.Instance.SaveUserProgress(level, xp);
        }

        UpdateHUD();
    }

    private void StopBath()
    {
        // Ends bathing, destroys UI bubbles, stops the shower animation and particles, then restores the instruction card
        bool wasBathing = bathing;
        bathing = false;

        for (int i = 0; i < bubbleRects.Count; i++)
        {
            if (bubbleRects[i] != null)
            {
                Destroy(bubbleRects[i].gameObject);
            }
        }

        bubbleRects.Clear();
        bubblePositions.Clear();
        bubblePhases.Clear();

        if (bubbleArea != null)
        {
            bubbleArea.gameObject.SetActive(false);
        }

        if (bubbleCountText != null)
        {
            bubbleCountText.gameObject.SetActive(false);
        }

        if (dog != null)
        {
            if (dog.animator != null)
            {
                dog.animator.SetBool("isBathing", false);
            }

            if (dog.bubbleParticles != null)
            {
                dog.bubbleParticles.Stop();
            }
        }

        if (wasBathing && dogSpawned && level < maxLevel && instructionText != null)
        {
            instructionText.text = dogName + " is here! Walk, play with a toy, feed, or bathe to reach Level " + maxLevel + ".";
        }
    }

    private void HideToy()
    {
        toyVisible = false;
        editorToy = false;
        spottedToy = false;

        if (toy != null)
        {
            toy.SetActive(false);
        }
    }

    private void HideBowl()
    {
        eating = false;

        if (bowlTimer != null)
        {
            StopCoroutine(bowlTimer);
            bowlTimer = null;
        }

        if (bowl != null)
        {
            bowl.SetActive(false);
        }
    }

    private void PlaySound(AudioClip clip)
    {
        if (dog != null && dog.audioSource != null && clip != null)
        {
            dog.audioSource.PlayOneShot(clip);
        }
    }

    private void UpdateHUD()
    {
        if (levelText != null)
        {
            levelText.text = "Level " + level;
        }

        if (xpText != null)
        {
            xpText.text = xp + " / " + xpPerLevel + " XP";
        }

        if (xpSlider != null)
        {
            xpSlider.value = (float)xp / xpPerLevel;
        }
    }

    private void ResetGame()
    {
        // Resets all session flags, cooldowns, XP and HUD panels back to the starting scan prompt
        dogSpawned = false;
        spottedToy = false;
        toyVisible = false;
        editorToy = false;
        playing = false;
        eating = false;
        toyCooldown = 0f;
        eatCooldown = 0f;
        level = 1;
        xp = 0;

        StopBath();
        HideBowl();

        if (careButtonsGroup != null)
        {
            careButtonsGroup.SetActive(false);
        }

        if (graduationPanel != null)
        {
            graduationPanel.SetActive(false);
        }

        if (feedbackPill != null)
        {
            feedbackPill.SetActive(false);
        }

        if (instructionText != null)
        {
            instructionText.text = "Place the Dog House Brochure on the floor and scan it to meet " + dogName + "!";
        }

        UpdateHUD();
    }

    private IEnumerator HideBowlLater(float delay)
    {
        yield return new WaitForSeconds(delay);
        HideBowl();
    }

    private IEnumerator HideEditorToyLater(float delay)
    {
        yield return new WaitForSeconds(delay);

        // only hide if a real AR toy card hasn't taken over since
        if (!toyVisible && editorToy)
        {
            editorToy = false;
            spottedToy = false;

            if (toy != null)
            {
                toy.SetActive(false);
            }
        }
    }

    private IEnumerator HopRoutine()
    {
        // Moves the dog up and down twice using abs(sin) across the duration, then snaps back to floorY
        if (dog == null)
        {
            yield break;
        }

        playing = true;

        float floorY = dog.transform.position.y;
        float duration = 0.7f;
        float elapsed = 0f;

        while (elapsed < duration && dog != null)
        {
            elapsed += Time.deltaTime;
            // two half-sine arcs give two hops peaking at 0.14m above floorY
            float hop = Mathf.Abs(Mathf.Sin((elapsed / duration) * Mathf.PI * 2f)) * 0.14f;
            Vector3 pos = dog.transform.position;
            dog.transform.position = new Vector3(pos.x, floorY + hop, pos.z);
            yield return null;
        }

        // snap back to exact floor height after the final frame
        if (dog != null)
        {
            Vector3 pos = dog.transform.position;
            dog.transform.position = new Vector3(pos.x, floorY, pos.z);
        }

        playing = false;
    }
}