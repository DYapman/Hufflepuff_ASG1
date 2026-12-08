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

    private enum DogMood
    {
        Happy,
        Hungry,
        Dirty,
        Bored,
        Sleepy
    }

    [Header("Pup Info")]
    public string dogName = "Hufflepuff";

    [Header("AR Manager")]
    public ARTrackedImageManager trackedImageManager;

    [Header("3D Prefabs")]
    public GameObject dogPrefab;
    public GameObject toyPrefab;
    public GameObject foodBowlPrefab;
    public GameObject dogBedPrefab;

    [Header("Food Bowl Settings")]
    public float bowlForwardOffset = 0.45f;
    public float bowlHeightOffset = 0.0f;
    public float bowlShowDuration = 2.8f;

    [Header("Dog Bed Settings")]
    public float bedForwardOffset = 0.0f;
    public float bedHeightOffset = 0.0f;
    public float sleepDuration = 3.5f;

    [Header("Leveling & Pacing")]
    public int maxLevel = 5;
    public int xpPerLevel = 60;
    public int feedXP = 10;
    public int bathXP = 15;
    public int toyXP = 15;
    public int sleepXP = 15;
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
    public TextMeshProUGUI moodText;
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
    private GameObject bed;

    private bool dogSpawned = false;
    private bool spottedToy = false;
    private bool toyVisible = false;
    private bool editorToy = false;
    private bool playing = false;
    private bool eating = false;
    private bool bathing = false;
    private bool sleeping = false;

    private float toyCooldown = 0f;
    private float eatCooldown = 0f;
    private float toySide = 1f;
    private float walkTimer = 0f;
    private float feedbackTimer = 0f;
    private int level = 1;
    private int xp = 0;

    private DogMood currentMood = DogMood.Hungry;
    private DogMood lastNeed = DogMood.Hungry;

    private Coroutine bowlTimer;
    private Coroutine sleepTimer;
    private Coroutine moodTimer;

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
        // Runs when this object activates, hooks into AR Foundation's tracked image event
        if (trackedImageManager != null)
        {
            trackedImageManager.trackablesChanged.AddListener(OnImagesChanged);
        }
    }

    private void OnDisable()
    {
        // Runs when disabled, unhooks the event so AR Foundation stops notifying an inactive script
        if (trackedImageManager != null)
        {
            trackedImageManager.trackablesChanged.RemoveListener(OnImagesChanged);
        }
    }

    private void Start()
    {
        // Runs once before the first frame, caches the parent Canvas for bubble bounds and resets the UI
        if (bubbleArea != null)
        {
            uiCanvas = bubbleArea.GetComponentInParent<Canvas>();
        }

        ResetGame();
    }

    private void Update()
    {
        // Runs every frame to tick timers, poll editor keys, move the dog and drive bath swiping
        UpdateTimers();
        CheckEditorKeys();

        if (!dogSpawned || dog == null || level >= maxLevel)
        {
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
        level = Mathf.Clamp(savedLevel, 1, maxLevel);
        xp = Mathf.Clamp(savedXP, 0, xpPerLevel);

        if (level >= maxLevel)
        {
            // fill the bar to 100% and jump straight into GraduationPanel
            xp = xpPerLevel;

            if (graduationPanel != null)
            {
                graduationPanel.SetActive(true);
            }

            if (careButtonsGroup != null)
            {
                careButtonsGroup.SetActive(false);
            }

            if (moodText != null)
            {
                moodText.gameObject.SetActive(false);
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
    /// Feeds the dog when hungry, spawns his bowl and gives feeding XP
    /// </summary>
    public void FeedDog()
    {
        if (dog == null || level >= maxLevel)
        {
            return;
        }

        if (eatCooldown > 0f)
        {
            ShowFeedback(dogName + " is still chewing!");
            return;
        }

        if (currentMood != DogMood.Hungry || sleeping)
        {
            ShowMoodHint(DogMood.Hungry);
            return;
        }

        eatCooldown = feedCooldown;
        eating = true;
        StopBath();
        StopSleep();

        if (dog.animator != null)
        {
            dog.animator.SetBool("isWalking", false);
            dog.animator.SetTrigger("doEat");
        }

        // flatten the dog's forward vector onto the floor plane so the bowl spawns right in front of him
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

            // restart the hide coroutine if a previous one is still running
            if (bowlTimer != null)
            {
                StopCoroutine(bowlTimer);
            }

            bowlTimer = StartCoroutine(HideBowlLater(bowlShowDuration));
        }

        // bark + hearts
        if (dog.heartParticles != null)
        {
            dog.heartParticles.Play();
        }

        PlaySound(dog.barkSound);
        AddXP(feedXP, "Yum!");
        SatisfyMood();
    }

    /// <summary>
    /// Playtime reaction when DogBehaviour hits a toy card or chase logic reaches the ball
    /// </summary>
    public void OnToyCardTouchedDog(Vector3 toyPos)
    {
        if (dog == null || toyCooldown > 0f || level >= maxLevel)
        {
            return;
        }

        if (currentMood != DogMood.Bored || sleeping)
        {
            ShowMoodHint(DogMood.Bored);
            return;
        }

        toyCooldown = 4.0f;
        StopBath();
        HideBowl();
        StopSleep();

        if (dog.animator != null)
        {
            dog.animator.SetBool("isWalking", false);
        }

        Vector3 flatTarget = new Vector3(toyPos.x, dog.transform.position.y, toyPos.z);
        dog.transform.LookAt(flatTarget);

        // hop in place + bark + hearts
        if (dog.heartParticles != null)
        {
            dog.heartParticles.Play();
        }

        PlaySound(dog.barkSound);
        StartCoroutine(HopRoutine());
        AddXP(toyXP, "Playtime!");
        SatisfyMood();

        // editorToy is set by SpawnEditorToy, hide the test ball shortly after play since no AR marker tracks it
        if (editorToy)
        {
            StartCoroutine(HideEditorToyLater(1.5f));
        }
    }

    /// <summary>
    /// Bath button entry point, starts bubble swiping when dirty or refreshes the count mid-bath
    /// </summary>
    public void StartBath()
    {
        if (dog == null || level >= maxLevel)
        {
            return;
        }

        if (bathing && bubbleRects.Count > 0)
        {
            // already mid-bath, show remaining count instead of respawning popped bubbles
            UpdateBubbleText(false);
            return;
        }

        if (currentMood != DogMood.Dirty || sleeping)
        {
            ShowMoodHint(DogMood.Dirty);
            return;
        }

        HideBowl();
        StopSleep();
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
    /// Puts the dog to sleep on his bed when sleepy and wakes him up after sleepDuration
    /// </summary>
    public void SleepDog()
    {
        if (dog == null || level >= maxLevel)
        {
            return;
        }

        if (sleeping)
        {
            ShowMoodHint(DogMood.Sleepy);
            return;
        }

        if (currentMood != DogMood.Sleepy)
        {
            ShowMoodHint(DogMood.Sleepy);
            return;
        }

        StopBath();
        HideBowl();
        sleeping = true;

        if (dog.animator != null)
        {
            dog.animator.SetBool("isWalking", false);
            dog.animator.SetBool("isSleeping", true);
        }

        // spawn the bed under the dog facing the same direction
        if (dogBedPrefab != null)
        {
            Vector3 flatForward = Vector3.ProjectOnPlane(dog.transform.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.01f)
            {
                flatForward = Vector3.forward;
            }

            Vector3 bedPos = dog.transform.position + flatForward * bedForwardOffset + Vector3.up * bedHeightOffset;
            Quaternion bedRot = Quaternion.Euler(0f, dog.transform.eulerAngles.y, 0f);

            if (bed == null)
            {
                bed = Instantiate(dogBedPrefab, bedPos, bedRot);
            }
            else
            {
                bed.SetActive(true);
                bed.transform.SetPositionAndRotation(bedPos, bedRot);
            }
        }

        if (instructionText != null)
        {
            instructionText.text = dogName + " is sleeping soundly...";
        }

        if (sleepTimer != null)
        {
            StopCoroutine(sleepTimer);
        }

        sleepTimer = StartCoroutine(WakeUpLater(sleepDuration));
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
    /// Graduation button handler, saves the pledge, clears the scene and returns to StartPanel
    /// </summary>
    public void SubmitPledgeAndRestart()
    {
        // stop running timers like bowl hide, sleep, mood switch or hops before clearing the scene
        StopAllCoroutines();
        bowlTimer = null;
        sleepTimer = null;
        moodTimer = null;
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
        StopSleep();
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
            // ignore marker scans while StartPanel is still covering the HUD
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
        // Spawns the dog once from Brochure_Card, or tracks the 3D toy and triggers awareness on Toy_Card
        string cardName = img.referenceImage.name;

        // TrackingState Tracking means AR Foundation currently has a live pose for this marker
        if (cardName == "Brochure_Card" && img.trackingState == TrackingState.Tracking && !dogSpawned)
        {
            SpawnDog(img.transform.position);
        }

        if ((cardName != "Toy_Card" && cardName != "Treat_Card") || toyPrefab == null)
        {
            return;
        }

        if (img.trackingState != TrackingState.Tracking)
        {
            // tracking dropped to Limited or None, hide the toy until it tracks cleanly again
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

        // read by UpdateMovement to chase a real AR toy card
        toyVisible = true;
        editorToy = false;

        // set once per appearance and cleared in HideToy or NextMoodLater so he doesn't re-bark every frame
        if (dogSpawned && dog != null && !spottedToy && level < maxLevel)
        {
            spottedToy = true;

            if (currentMood != DogMood.Bored || sleeping)
            {
                ShowMoodHint(DogMood.Bored);
                return;
            }

            StopBath();
            HideBowl();
            StopSleep();

            Vector3 flatTarget = new Vector3(toy.transform.position.x, dog.transform.position.y, toy.transform.position.z);
            dog.transform.LookAt(flatTarget);
            PlaySound(dog.barkSound);
            ShowFeedback(dogName + " spotted the ball! Here he comes!");
        }
    }

    private void SpawnDog(Vector3 spawnPos)
    {
        // Instantiates the dog in world space, turns him toward the camera, unlocks care buttons and sets Hungry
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

            currentMood = DogMood.Hungry;
            lastNeed = DogMood.Hungry;
            UpdateMoodUI();
        }

        if (FirebaseManager.Instance != null)
        {
            FirebaseManager.Instance.AddGlobalSelection();
        }

        UpdateHUD();
    }

    private void UpdateTimers()
    {
        // keep the feedback pill up while bathing so the bubble count stays readable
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
    /// Space, W and T shortcuts for testing in the Editor without AR markers
    /// </summary>
    private void CheckEditorKeys()
    {
        if (Keyboard.current == null || FirebaseManager.Instance == null || !FirebaseManager.Instance.hudPanel.activeInHierarchy)
        {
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
        // Drops a test ball left or right of the editor camera on the dog's floor plane so he runs to it
        if (dog == null || Camera.main == null || playing || toyCooldown > 0f)
        {
            return;
        }

        if (currentMood != DogMood.Bored || sleeping)
        {
            ShowMoodHint(DogMood.Bored);
            return;
        }

        StopBath();
        HideBowl();
        StopSleep();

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

        // swap toySide if he is already close to that spot so he has room to run across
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

        editorToy = true;
        spottedToy = true;

        Vector3 flatLook = new Vector3(toy.transform.position.x, dog.transform.position.y, toy.transform.position.z);
        dog.transform.LookAt(flatLook);
        PlaySound(dog.barkSound);
        ShowFeedback(dogName + " spotted the ball! Here he comes!");
    }

    private void UpdateMovement()
    {
        // Chases the active toy ball when bored, otherwise follows the camera when the player moves away
        // pauses chasing while bathing, eating, sleeping or hopping
        bool shouldChaseToy = currentMood == DogMood.Bored
            && (toyVisible || editorToy)
            && toy != null
            && toy.activeInHierarchy
            && toyCooldown <= 0f
            && !bathing
            && !eating
            && !sleeping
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
            return;
        }

        if (bathing || eating || sleeping || playing)
        {
            // stay planted while another action is active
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

            // give walk XP on a steady interval while he trots after the player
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
        // Floats the UI bubbles, reads touch or pointer drag and pops whichever bubble the swipe hits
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

        // check Touchscreen first for mobile, then fall back to Pointer so mouse drag works in the Editor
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
                SatisfyMood();
            }

            return;
        }

        if (moveDelta < 1.0f)
        {
            return;
        }

        // ScreenSpaceOverlay canvases take null for the camera parameter in RectangleContainsScreenPoint
        Camera uiCam = uiCanvas != null && uiCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? uiCanvas.worldCamera : null;

        // walk backwards so RemoveAt doesn't shift indexes we haven't checked yet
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
                SatisfyMood();
            }
        }
    }

    /// <summary>
    /// Lays out bath bubbles on a shuffled grid so they spread across the screen
    /// </summary>
    private void SpawnBubbles()
    {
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
            // UI bubble slots aren't assigned, UpdateBath will use the swipe fallback
            return;
        }

        bubbleArea.gameObject.SetActive(true);

        if (uiCanvas == null)
        {
            uiCanvas = bubbleArea.GetComponentInParent<Canvas>();
        }

        // force a Unity layout pass before reading rect dimensions on the first bath
        Canvas.ForceUpdateCanvases();

        RectTransform canvasRect = uiCanvas != null ? uiCanvas.GetComponent<RectTransform>() : null;

        // use bubbleArea if it's at least 400x400, otherwise fall back to a middle band of the canvas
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

        // shuffle grid cells so each bath gets a different layout
        for (int i = cellIndices.Count - 1; i > 0; i--)
        {
            int swap = Random.Range(0, i + 1);
            int tmp = cellIndices[i];
            cellIndices[i] = cellIndices[swap];
            cellIndices[swap] = tmp;
        }

        float cellW = usableW / cols;
        float cellH = usableH / rows;

        // place one bubble per cell with a small random offset and scale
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

    private void UpdateMoodUI()
    {
        if (moodText != null)
        {
            moodText.gameObject.SetActive(true);
            moodText.text = "Mood: " + currentMood.ToString();
        }

        if (instructionText == null)
        {
            return;
        }

        switch (currentMood)
        {
            case DogMood.Hungry:
                instructionText.text = dogName + " is hungry! Tap Feed to give him a meal.";
                break;
            case DogMood.Dirty:
                instructionText.text = dogName + " feels dirty! Tap Bathe to scrub him clean.";
                break;
            case DogMood.Bored:
                instructionText.text = dogName + " is bored! Show the Toy Card to play.";
                break;
            case DogMood.Sleepy:
                instructionText.text = dogName + " is sleepy! Tap Sleep to tuck him in.";
                break;
            default:
                instructionText.text = dogName + " is happy! Wait a moment for his next need.";
                break;
        }
    }

    /// <summary>
    /// Writes a hint to instructionText when the player tries the wrong care action
    /// </summary>
    /// <param name="attempted">mood the player tried to satisfy</param>
    private void ShowMoodHint(DogMood attempted)
    {
        if (instructionText == null)
        {
            return;
        }

        if (sleeping)
        {
            instructionText.text = dogName + " is taking a nap - let him rest!";
            return;
        }

        if (currentMood == DogMood.Happy)
        {
            instructionText.text = dogName + " is happy right now - give him a moment!";
            return;
        }

        string needHint = "";
        switch (currentMood)
        {
            case DogMood.Hungry:
                needHint = "he's hungry! Tap Feed.";
                break;
            case DogMood.Dirty:
                needHint = "he needs a bath! Tap Bathe.";
                break;
            case DogMood.Bored:
                needHint = "he's bored! Show the Toy Card.";
                break;
            default:
                needHint = "he's sleepy! Tap Sleep.";
                break;
        }

        switch (attempted)
        {
            case DogMood.Hungry:
                instructionText.text = dogName + " isn't hungry right now - " + needHint;
                break;
            case DogMood.Dirty:
                instructionText.text = dogName + " isn't dirty right now - " + needHint;
                break;
            case DogMood.Bored:
                instructionText.text = dogName + " doesn't want to play right now - " + needHint;
                break;
            default:
                instructionText.text = dogName + " isn't sleepy right now - " + needHint;
                break;
        }
    }

    private void SatisfyMood()
    {
        // Switches the dog to Happy after a care need is met, then starts NextMoodLater for the next need
        if (level >= maxLevel)
        {
            return;
        }

        currentMood = DogMood.Happy;
        UpdateMoodUI();

        if (moodTimer != null)
        {
            StopCoroutine(moodTimer);
        }

        moodTimer = StartCoroutine(NextMoodLater(3.0f));
    }

    private void AddXP(int baseAmount, string actionLabel)
    {
        // Applies any active 2X boost, carries leftover XP across level-ups, checks graduation, then saves and refreshes the HUD
        if (level >= maxLevel)
        {
            return;
        }

        int multiplier = FirebaseManager.Instance != null && FirebaseManager.Instance.isDoubleXPActive ? 2 : 1;
        int gained = baseAmount * multiplier;
        xp += gained;

        string boostTag = multiplier == 2 ? " (2X)" : "";
        ShowFeedback(actionLabel + " +" + gained + " XP" + boostTag);

        // while loop carries extra XP into the next level if one action overflows xpPerLevel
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
                xp = xpPerLevel;
                StopBath();
                HideBowl();
                StopSleep();

                if (moodTimer != null)
                {
                    StopCoroutine(moodTimer);
                    moodTimer = null;
                }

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

                if (moodText != null)
                {
                    moodText.gameObject.SetActive(false);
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
        // Ends bathing, destroys UI bubbles, stops shower FX and restores the mood prompt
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

        if (wasBathing && dogSpawned && level < maxLevel)
        {
            UpdateMoodUI();
        }
    }

    private void StopSleep()
    {
        // Ends sleeping, clears the sleep coroutine, stops the animation and hides the bed
        sleeping = false;

        if (sleepTimer != null)
        {
            StopCoroutine(sleepTimer);
            sleepTimer = null;
        }

        if (dog != null && dog.animator != null)
        {
            dog.animator.SetBool("isSleeping", false);
        }

        if (bed != null)
        {
            bed.SetActive(false);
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
        // Clears session flags, cooldowns, mood, XP and HUD panels back to the starting scan prompt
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
        currentMood = DogMood.Hungry;
        lastNeed = DogMood.Hungry;

        if (moodTimer != null)
        {
            StopCoroutine(moodTimer);
            moodTimer = null;
        }

        StopBath();
        HideBowl();
        StopSleep();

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

        if (moodText != null)
        {
            moodText.gameObject.SetActive(false);
        }

        if (instructionText != null)
        {
            instructionText.text = "Place the Dog House Brochure on the floor and scan it to meet " + dogName + "!";
        }

        UpdateHUD();
    }

    private IEnumerator WakeUpLater(float delay)
    {
        // Lets the dog nap on the bed for delay seconds, then wakes him up and awards nap XP
        yield return new WaitForSeconds(delay);
        sleepTimer = null;
        StopSleep();

        if (!dogSpawned || dog == null || level >= maxLevel)
        {
            yield break;
        }

        if (dog.heartParticles != null)
        {
            dog.heartParticles.Play();
        }

        PlaySound(dog.barkSound);
        AddXP(sleepXP, "Good nap!");
        SatisfyMood();
    }

    private IEnumerator NextMoodLater(float delay)
    {
        // Waits during Happy, then rolls a new need that differs from lastNeed
        yield return new WaitForSeconds(delay);
        moodTimer = null;

        if (!dogSpawned || dog == null || level >= maxLevel)
        {
            yield break;
        }

        DogMood nextMood = lastNeed;
        while (nextMood == lastNeed)
        {
            int roll = Random.Range(0, 4);
            switch (roll)
            {
                case 0:
                    nextMood = DogMood.Hungry;
                    break;
                case 1:
                    nextMood = DogMood.Dirty;
                    break;
                case 2:
                    nextMood = DogMood.Bored;
                    break;
                default:
                    nextMood = DogMood.Sleepy;
                    break;
            }
        }

        currentMood = nextMood;
        lastNeed = nextMood;

        // clear spottedToy so an already-visible AR toy card triggers awareness right away
        if (currentMood == DogMood.Bored)
        {
            spottedToy = false;
        }

        UpdateMoodUI();
    }

    private IEnumerator HideBowlLater(float delay)
    {
        yield return new WaitForSeconds(delay);
        HideBowl();
    }

    private IEnumerator HideEditorToyLater(float delay)
    {
        yield return new WaitForSeconds(delay);

        // only hide if a real AR card hasn't taken over since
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
        // Lifts the dog through two abs(sin) hops over the duration, then snaps back to floorY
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
            // two half-sine arcs give two short hops above floorY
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