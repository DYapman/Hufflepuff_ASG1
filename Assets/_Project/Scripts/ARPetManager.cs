using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using TMPro;

/// <summary>
/// Controls AR image tracking, pet care interactions, bubble swiping, and XP progression.
/// </summary>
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

    /// <summary>
    /// Tracks the active bowl hide timer so repeated feeds restart it cleanly.
    /// </summary>
    private Coroutine bowlTimer;

    private List<RectTransform> bubbleRects = new List<RectTransform>();
    private List<Vector2> bubblePositions = new List<Vector2>();
    private List<float> bubblePhases = new List<float>();
    private Canvas uiCanvas;

    /// <summary>
    /// Stores the shared instance of this script when the scene loads.
    /// </summary>
    private void Awake()
    {
        // Save a reference to this script so FirebaseManager and DogBehaviour can reach it
        Instance = this;
    }

    /// <summary>
    /// Subscribes to tracked image events when this object is enabled.
    /// </summary>
    private void OnEnable()
    {
        // Start listening for scanned AR images
        if (trackedImageManager != null)
        {
            trackedImageManager.trackablesChanged.AddListener(OnImagesChanged);
        }
    }

    /// <summary>
    /// Unsubscribes from tracked image events when this object is disabled.
    /// </summary>
    private void OnDisable()
    {
        // Stop listening when disabled so no stray event listener stays attached
        if (trackedImageManager != null)
        {
            trackedImageManager.trackablesChanged.RemoveListener(OnImagesChanged);
        }
    }

    /// <summary>
    /// Caches the parent canvas and resets the UI to the starting state.
    /// </summary>
    private void Start()
    {
        // Grab the parent canvas so we can measure screen bounds for the bath bubbles
        if (bubbleArea != null)
        {
            uiCanvas = bubbleArea.GetComponentInParent<Canvas>();
        }

        // Start with a fresh HUD before any marker is scanned
        ResetGame();
    }

    /// <summary>
    /// Applies saved level and XP loaded by FirebaseManager after signing in.
    /// </summary>
    /// <param name="savedLevel">level loaded from the player's save</param>
    /// <param name="savedXP">XP loaded from the player's save</param>
    /// <param name="showWelcomeBack">whether to show a welcome back message</param>
    public void ApplyLoadedProgress(int savedLevel, int savedXP, bool showWelcomeBack)
    {
        // Clamp loaded values so they stay inside the current level limits
        level = Mathf.Clamp(savedLevel, 1, maxLevel);
        xp = Mathf.Clamp(savedXP, 0, xpPerLevel);

        if (level >= maxLevel)
        {
            // Open the graduation screen right away if this account already reached max level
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

        // Refresh the HUD level label, XP label, and progress slider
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

    /// <summary>
    /// Processes added, updated, and removed AR tracked images.
    /// </summary>
    /// <param name="args">event data with changed tracked images</param>
    private void OnImagesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> args)
    {
        // Ignore scans while StartPanel is still covering the HUD
        bool canTrack = true;
        if (FirebaseManager.Instance != null && !FirebaseManager.Instance.hudPanel.activeInHierarchy)
        {
            canTrack = false;
        }

        if (canTrack)
        {
            // Handle newly detected markers
            foreach (ARTrackedImage img in args.added)
            {
                UpdateImage(img);
            }

            // Handle markers that moved or changed tracking state
            foreach (ARTrackedImage img in args.updated)
            {
                UpdateImage(img);
            }

            // Hide the toy when its marker leaves tracking
            foreach (KeyValuePair<TrackableId, ARTrackedImage> kvp in args.removed)
            {
                if (kvp.Value != null)
                {
                    string removedName = kvp.Value.referenceImage.name;
                    if (removedName == "Toy_Card" || removedName == "Treat_Card")
                    {
                        toyVisible = false;
                        editorToy = false;
                        spottedToy = false;

                        if (toy != null)
                        {
                            toy.SetActive(false);
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Updates Hufflepuff or the 3D toy based on the tracked reference image.
    /// </summary>
    /// <param name="img">tracked image returned by AR Foundation</param>
    private void UpdateImage(ARTrackedImage img)
    {
        string cardName = img.referenceImage.name;

        // Spawn Hufflepuff upright once when the brochure card is tracked
        if (cardName == "Brochure_Card" && img.trackingState == TrackingState.Tracking && !dogSpawned)
        {
            SpawnDog(img.transform.position);
        }

        // Spawn or move the 3D toy when the toy card is tracked
        if ((cardName == "Toy_Card" || cardName == "Treat_Card") && toyPrefab != null)
        {
            if (img.trackingState == TrackingState.Tracking)
            {
                if (toy == null)
                {
                    toy = Instantiate(toyPrefab, img.transform.position, img.transform.rotation);
                }
                else
                {
                    toy.SetActive(true);
                    toy.transform.SetPositionAndRotation(img.transform.position, img.transform.rotation);
                }

                toyVisible = true;
                editorToy = false;

                // Make Hufflepuff notice the toy card the moment it enters view
                if (dogSpawned && dog != null && !spottedToy && level < maxLevel)
                {
                    spottedToy = true;
                    StopBath();
                    HideBowl();

                    // Turn Hufflepuff flat on the floor toward the toy
                    Vector3 flatTarget = new Vector3(toy.transform.position.x, dog.transform.position.y, toy.transform.position.z);
                    dog.transform.LookAt(flatTarget);

                    if (dog.audioSource != null && dog.barkSound != null)
                    {
                        dog.audioSource.PlayOneShot(dog.barkSound);
                    }

                    ShowFeedback(dogName + " spotted the ball! Here he comes!");
                }
            }
            else
            {
                // Hide the toy if tracking drops
                toyVisible = false;
                editorToy = false;
                spottedToy = false;

                if (toy != null)
                {
                    toy.SetActive(false);
                }
            }
        }
    }

    /// <summary>
    /// Spawns Hufflepuff at the given world position and unlocks the care controls.
    /// </summary>
    /// <param name="spawnPos">world position where Hufflepuff spawns</param>
    private void SpawnDog(Vector3 spawnPos)
    {
        // Instantiate Hufflepuff upright in world space so he can walk freely
        dogSpawned = true;
        GameObject spawned = Instantiate(dogPrefab, spawnPos, Quaternion.identity);
        dog = spawned.GetComponent<DogBehaviour>();

        // Face Hufflepuff toward the camera when he spawns
        if (Camera.main != null && dog != null)
        {
            Vector3 flatCam = new Vector3(Camera.main.transform.position.x, dog.transform.position.y, Camera.main.transform.position.z);
            dog.transform.LookAt(flatCam);
        }

        // Show the care controls if the player has not graduated yet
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

        // Record this adoption session in Firebase
        if (FirebaseManager.Instance != null)
        {
            FirebaseManager.Instance.AddGlobalSelection();
        }

        // Refresh the HUD values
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

    /// <summary>
    /// Updates timers, editor shortcuts, pet movement, toy chasing, and bubble swiping each frame.
    /// </summary>
    private void Update()
    {
        // Hide the coral feedback pill after 3 seconds, unless bathing so the bubble count stays visible
        if (feedbackTimer > 0f && !bathing)
        {
            feedbackTimer -= Time.deltaTime;
            if (feedbackTimer <= 0f && feedbackPill != null)
            {
                feedbackPill.SetActive(false);
            }
        }

        // Tick down the toy and feeding cooldown timers
        if (toyCooldown > 0f)
        {
            toyCooldown -= Time.deltaTime;
        }

        if (eatCooldown > 0f)
        {
            eatCooldown -= Time.deltaTime;
        }

        // Keyboard test shortcuts for the Unity Editor once the HUD is active
        if (Keyboard.current != null && FirebaseManager.Instance != null && FirebaseManager.Instance.hudPanel.activeInHierarchy)
        {
            if (!dogSpawned && Keyboard.current.spaceKey.wasPressedThisFrame && Camera.main != null)
            {
                // Spawn Hufflepuff 2 meters in front of the editor camera
                Vector3 inFront = Camera.main.transform.position + Camera.main.transform.forward * 2.0f + Vector3.down * 0.5f;
                SpawnDog(inFront);
            }
            else if (dogSpawned && level < maxLevel)
            {
                // Press W to simulate walking XP
                if (Keyboard.current.wKey.wasPressedThisFrame)
                {
                    AddXP(walkXP, "Great walk!");
                }

                // Press T to drop the toy ball left or right so Hufflepuff runs to it
                if (Keyboard.current.tKey.wasPressedThisFrame)
                {
                    if (dog != null && Camera.main != null && !playing && toyCooldown <= 0f)
                    {
                        StopBath();
                        HideBowl();

                        // Project camera directions onto the floor so the ball stays level with Hufflepuff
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

                        // Flip to the other side if Hufflepuff is already standing near that spot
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

                        if (toyPrefab != null)
                        {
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

                            // Turn Hufflepuff toward the ball and bark
                            Vector3 flatLook = new Vector3(toy.transform.position.x, dog.transform.position.y, toy.transform.position.z);
                            dog.transform.LookAt(flatLook);

                            if (dog.audioSource != null && dog.barkSound != null)
                            {
                                dog.audioSource.PlayOneShot(dog.barkSound);
                            }

                            ShowFeedback(dogName + " spotted the ball! Here he comes!");
                        }
                        else
                        {
                            Debug.LogWarning("Toy Prefab is empty! Drag ToyPrefab into GameManager -> ARPetManager -> Toy Prefab.");
                        }
                    }
                }
            }
        }

        // Run movement, toy chasing, and bath bubble swiping once Hufflepuff is active
        if (dogSpawned && dog != null && level < maxLevel)
        {
            // Check if Hufflepuff should chase the toy ball right now
            bool shouldChaseToy = (toyVisible || editorToy)
                                  && toy != null
                                  && toy.activeInHierarchy
                                  && toyCooldown <= 0f
                                  && !bathing
                                  && !eating
                                  && !playing;

            if (shouldChaseToy)
            {
                // Run toward the ball until Hufflepuff gets close enough to play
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
            }
            else
            {
                // Otherwise follow the player's camera when they move away
                if (Camera.main != null)
                {
                    if (bathing || eating || playing)
                    {
                        // Keep Hufflepuff still while bathing, eating, or hopping
                        if (dog.animator != null)
                        {
                            dog.animator.SetBool("isWalking", false);
                        }
                    }
                    else
                    {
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

                            // Give walking XP every 2.5 seconds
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
                }
            }

            // Animate the floating bath bubbles and check for finger or mouse swipes
            if (bathing)
            {
                // Float each bubble gently using sine and cosine waves
                for (int i = 0; i < bubbleRects.Count; i++)
                {
                    if (bubbleRects[i] != null)
                    {
                        float bobY = Mathf.Sin(Time.time * 3.0f + bubblePhases[i]) * 14f;
                        float bobX = Mathf.Cos(Time.time * 2.0f + bubblePhases[i]) * 8f;
                        bubbleRects[i].anchoredPosition = bubblePositions[i] + new Vector2(bobX, bobY);
                    }
                }

                // Read finger touch on phone or mouse drag in Unity Editor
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

                if (pressing)
                {
                    if (bubbleRects.Count > 0)
                    {
                        // Require actual movement so resting a finger does not pop bubbles
                        if (moveDelta >= 1.0f)
                        {
                            Camera uiCam = null;
                            if (uiCanvas != null && uiCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                            {
                                uiCam = uiCanvas.worldCamera;
                            }

                            // Loop backwards so removing a popped bubble does not shift unchecked indexes
                            for (int i = bubbleRects.Count - 1; i >= 0; i--)
                            {
                                RectTransform rect = bubbleRects[i];
                                if (rect != null && RectTransformUtility.RectangleContainsScreenPoint(rect, screenPos, uiCam))
                                {
                                    // Destroy the bubble and remove it from the lists
                                    Destroy(rect.gameObject);
                                    bubbleRects.RemoveAt(i);
                                    bubblePositions.RemoveAt(i);
                                    bubblePhases.RemoveAt(i);

                                    // Play the bubble pop clip, or fall back to Hufflepuff's bark
                                    AudioClip popClip = dog.barkSound;
                                    if (bubblePopSound != null)
                                    {
                                        popClip = bubblePopSound;
                                    }

                                    if (dog.audioSource != null && popClip != null)
                                    {
                                        dog.audioSource.PlayOneShot(popClip);
                                    }

                                    if (bubbleRects.Count > 0)
                                    {
                                        // Update the remaining bubble counter on the HUD
                                        int left = bubbleRects.Count;
                                        string bubbleWord = "bubbles";
                                        if (left == 1)
                                        {
                                            bubbleWord = "bubble";
                                        }

                                        if (bubbleCountText != null)
                                        {
                                            bubbleCountText.gameObject.SetActive(true);
                                            bubbleCountText.text = "Bubbles left: " + left + " / " + bubblesToPop;
                                        }

                                        if (instructionText != null)
                                        {
                                            instructionText.text = "Swipe to pop all bubbles! (" + left + " " + bubbleWord + " left)";
                                        }

                                        if (left == 1)
                                        {
                                            ShowFeedback("Pop! 1 bubble left — almost done!");
                                        }
                                        else
                                        {
                                            ShowFeedback("Pop! " + left + " / " + bubblesToPop + " bubbles left!");
                                        }
                                    }
                                    else
                                    {
                                        // Last bubble popped, so finish the bath and award XP
                                        StopBath();

                                        if (dog.heartParticles != null)
                                        {
                                            dog.heartParticles.Play();
                                        }

                                        if (dog.audioSource != null && dog.barkSound != null)
                                        {
                                            dog.audioSource.PlayOneShot(dog.barkSound);
                                        }

                                        AddXP(bathXP, "Squeaky clean!");
                                    }
                                }
                            }
                        }
                    }
                    else if (moveDelta > 8f)
                    {
                        // Fallback swipe completion if no UI bubble prefab is assigned
                        StopBath();

                        if (dog.heartParticles != null)
                        {
                            dog.heartParticles.Play();
                        }

                        if (dog.audioSource != null && dog.barkSound != null)
                        {
                            dog.audioSource.PlayOneShot(dog.barkSound);
                        }

                        AddXP(bathXP, "Squeaky clean!");
                    }
                }
            }
        }
    }

    /// <summary>
    /// Feeds Hufflepuff, spawns his food bowl in front of him, and awards feeding XP.
    /// </summary>
    public void FeedDog()
    {
        if (dog != null && level < maxLevel)
        {
            if (eatCooldown > 0f)
            {
                // Prevent spamming the Feed button while Hufflepuff is still chewing
                ShowFeedback(dogName + " is still chewing!");
            }
            else
            {
                eatCooldown = feedCooldown;
                eating = true;
                StopBath();

                // Trigger the eating animation
                if (dog.animator != null)
                {
                    dog.animator.SetBool("isWalking", false);
                    dog.animator.SetTrigger("doEat");
                }

                // Spawn the food bowl flat on the floor in front of Hufflepuff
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

                    // Restart the timer that clears the bowl once Hufflepuff finishes eating
                    if (bowlTimer != null)
                    {
                        StopCoroutine(bowlTimer);
                    }

                    bowlTimer = StartCoroutine(HideBowlLater(bowlShowDuration));
                }

                // Burst hearts, bark, and give feeding XP
                if (dog.heartParticles != null)
                {
                    dog.heartParticles.Play();
                }

                if (dog.audioSource != null && dog.barkSound != null)
                {
                    dog.audioSource.PlayOneShot(dog.barkSound);
                }

                AddXP(feedXP, "Yum!");
            }
        }
    }

    /// <summary>
    /// Triggers playful hopping, hearts, sound, and XP when Hufflepuff reaches the toy.
    /// </summary>
    /// <param name="toyPos">world position of the toy ball</param>
    public void OnToyCardTouchedDog(Vector3 toyPos)
    {
        if (dog != null && toyCooldown <= 0f && level < maxLevel)
        {
            toyCooldown = 4.0f;
            StopBath();
            HideBowl();

            if (dog.animator != null)
            {
                dog.animator.SetBool("isWalking", false);
            }

            // Face Hufflepuff toward the toy ball
            Vector3 flatTarget = new Vector3(toyPos.x, dog.transform.position.y, toyPos.z);
            dog.transform.LookAt(flatTarget);

            // Burst hearts, bark, do two playful hops, and give playtime XP
            if (dog.heartParticles != null)
            {
                dog.heartParticles.Play();
            }

            if (dog.audioSource != null && dog.barkSound != null)
            {
                dog.audioSource.PlayOneShot(dog.barkSound);
            }

            StartCoroutine(HopRoutine());
            AddXP(toyXP, "Playtime!");

            // Clear the test ball shortly after playtime when testing in the Editor
            if (editorToy)
            {
                StartCoroutine(HideEditorToyLater(1.5f));
            }
        }
    }

    /// <summary>
    /// Starts the bath shower animation and spreads swipeable bubble sprites across the screen.
    /// </summary>
    public void StartBath()
    {
        if (dog != null && level < maxLevel)
        {
            // Remind the player how many bubbles are left if a bath is already in progress
            if (bathing && bubbleRects.Count > 0)
            {
                int left = bubbleRects.Count;
                string bubbleWord = "bubbles";
                if (left == 1)
                {
                    bubbleWord = "bubble";
                }

                if (bubbleCountText != null)
                {
                    bubbleCountText.gameObject.SetActive(true);
                    bubbleCountText.text = "Bubbles left: " + left + " / " + bubblesToPop;
                }

                if (instructionText != null)
                {
                    instructionText.text = "Swipe to pop all bubbles! (" + left + " " + bubbleWord + " left)";
                }

                ShowFeedback("Swipe " + left + " bubbles to wash " + dogName + "!");
            }
            else
            {
                HideBowl();
                bathing = true;

                // Switch Hufflepuff to the shower animation and play 3D bubble particles
                if (dog.animator != null)
                {
                    dog.animator.SetBool("isWalking", false);
                    dog.animator.SetBool("isBathing", true);
                }

                if (dog.bubbleParticles != null)
                {
                    dog.bubbleParticles.Play();
                }

                // Clear any leftover UI bubbles before spawning a new set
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

                if (bubbleArea != null && bubbleUIPrefab != null)
                {
                    bubbleArea.gameObject.SetActive(true);

                    if (uiCanvas == null)
                    {
                        uiCanvas = bubbleArea.GetComponentInParent<Canvas>();
                    }

                    // Force a canvas update so rect width and height are accurate right away
                    Canvas.ForceUpdateCanvases();

                    RectTransform canvasRect = null;
                    if (uiCanvas != null)
                    {
                        canvasRect = uiCanvas.GetComponent<RectTransform>();
                    }

                    // Calculate a wide safe region so bubbles spread out without covering top or bottom UI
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

                    // Split the area into grid cells so bubbles do not clump together
                    int count = Mathf.Max(1, bubblesToPop);
                    int cols = 2;

                    if (usableW >= usableH)
                    {
                        cols = Mathf.CeilToInt(Mathf.Sqrt(count));
                    }
                    else
                    {
                        if (count > 8)
                        {
                            cols = 3;
                        }
                        else
                        {
                            cols = 2;
                        }
                    }

                    int rows = Mathf.CeilToInt((float)count / cols);

                    // Build a list of cell indexes and shuffle them so each bath layout feels fresh
                    List<int> cellIndices = new List<int>(cols * rows);
                    for (int c = 0; c < cols * rows; c++)
                    {
                        cellIndices.Add(c);
                    }

                    for (int i = cellIndices.Count - 1; i > 0; i--)
                    {
                        int swap = Random.Range(0, i + 1);
                        int tmp = cellIndices[i];
                        cellIndices[i] = cellIndices[swap];
                        cellIndices[swap] = tmp;
                    }

                    float cellW = usableW / cols;
                    float cellH = usableH / rows;

                    // Spawn one bubble in each shuffled cell with a small random offset
                    for (int i = 0; i < count; i++)
                    {
                        GameObject bubbleObj = Instantiate(bubbleUIPrefab, bubbleArea);
                        RectTransform rt = bubbleObj.GetComponent<RectTransform>();

                        if (rt != null)
                        {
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
                }

                // Show the starting bubble swipe prompt
                if (bubbleRects.Count > 0)
                {
                    int left = bubbleRects.Count;
                    string bubbleWord = "bubbles";
                    if (left == 1)
                    {
                        bubbleWord = "bubble";
                    }

                    if (bubbleCountText != null)
                    {
                        bubbleCountText.gameObject.SetActive(true);
                        bubbleCountText.text = "Bubbles left: " + left + " / " + bubblesToPop;
                    }

                    if (instructionText != null)
                    {
                        instructionText.text = "Swipe to pop all bubbles! (" + left + " " + bubbleWord + " left)";
                    }

                    ShowFeedback("Swipe " + left + " bubbles to wash " + dogName + "!");
                }
                else
                {
                    ShowFeedback("Swipe across screen to scrub " + dogName + "!");
                }
            }
        }
    }

    /// <summary>
    /// Displays a temporary message in the coral feedback pill.
    /// </summary>
    /// <param name="msg">text to show in the feedback pill</param>
    public void ShowFeedback(string msg)
    {
        // Reveal the pill and update its text
        if (feedbackPill != null)
        {
            feedbackPill.SetActive(true);
        }

        if (feedbackText != null)
        {
            feedbackText.text = msg;
        }

        // Reset the auto-hide countdown to 3 seconds
        feedbackTimer = 3.0f;
    }

    /// <summary>
    /// Saves the graduation pledge, clears the scene, and returns to the start screen.
    /// </summary>
    public void SubmitPledgeAndRestart()
    {
        // Stop any running coroutines so timers do not fire after restart
        StopAllCoroutines();
        bowlTimer = null;
        playing = false;

        // Save the pledge and reset this player's cloud save for the next playthrough
        if (pledgeInput != null && FirebaseManager.Instance != null)
        {
            FirebaseManager.Instance.SavePledge(pledgeInput.text);
            FirebaseManager.Instance.SaveUserProgress(1, 0);
            pledgeInput.text = "";
        }

        // Remove Hufflepuff from the scene
        if (dog != null)
        {
            Destroy(dog.gameObject);
        }

        // Hide the toy and bowl and reset the HUD
        toyVisible = false;
        editorToy = false;
        spottedToy = false;

        if (toy != null)
        {
            toy.SetActive(false);
        }

        HideBowl();
        ResetGame();

        // Return to the login screen
        if (FirebaseManager.Instance != null)
        {
            FirebaseManager.Instance.hudPanel.SetActive(false);
            FirebaseManager.Instance.startPanel.SetActive(true);
        }
    }

    /// <summary>
    /// Adds XP, handles level-ups and graduation, and saves progress to Firebase.
    /// </summary>
    /// <param name="baseAmount">XP gained before any 2X boost</param>
    /// <param name="actionLabel">short label describing the care action</param>
    private void AddXP(int baseAmount, string actionLabel)
    {
        if (level < maxLevel)
        {
            // Double the XP gain if the web dashboard 2X boost is active
            int multiplier = 1;
            if (FirebaseManager.Instance != null && FirebaseManager.Instance.isDoubleXPActive)
            {
                multiplier = 2;
            }

            int gained = baseAmount * multiplier;
            xp += gained;

            string boostTag = "";
            if (multiplier == 2)
            {
                boostTag = " (2X)";
            }

            ShowFeedback(actionLabel + " +" + gained + " XP" + boostTag);

            // Carry extra XP into the next level when levelling up
            bool leveledUp = false;
            while (xp >= xpPerLevel && level < maxLevel)
            {
                xp -= xpPerLevel;
                level++;
                leveledUp = true;
            }

            if (leveledUp)
            {
                if (dog != null && dog.audioSource != null && dog.levelUpSound != null)
                {
                    dog.audioSource.PlayOneShot(dog.levelUpSound);
                }

                if (FirebaseManager.Instance != null)
                {
                    FirebaseManager.Instance.SaveDogLevel(level);
                }

                // Trigger graduation when Hufflepuff hits max level
                if (level >= maxLevel)
                {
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

            // Save this player's updated level and XP to Firebase
            if (FirebaseManager.Instance != null)
            {
                FirebaseManager.Instance.SaveUserProgress(level, xp);
            }

            // Refresh the HUD bar and labels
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
    }

    /// <summary>
    /// Ends the bath state, destroys all UI bubbles, and restores the default instruction text.
    /// </summary>
    private void StopBath()
    {
        bool wasBathing = bathing;
        bathing = false;

        // Destroy all spawned bubble UI objects and clear their lists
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

        // Stop the shower animation and 3D bubble particles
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

        // Put back the normal gameplay instruction after bathing finishes
        if (wasBathing && dogSpawned && level < maxLevel && instructionText != null)
        {
            instructionText.text = dogName + " is here! Walk, play with a toy, feed, or bathe to reach Level " + maxLevel + ".";
        }
    }

    /// <summary>
    /// Hides the food bowl and lets Hufflepuff walk again.
    /// </summary>
    private void HideBowl()
    {
        eating = false;

        // Cancel any active bowl hide timer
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

    /// <summary>
    /// Resets all session flags and HUD panels back to the starting state.
    /// </summary>
    private void ResetGame()
    {
        // Reset gameplay flags, cooldowns, and progression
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

        // Hide gameplay panels until Hufflepuff is scanned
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

        // Reset the HUD level label, XP label, and progress slider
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

    /// <summary>
    /// Waits until Hufflepuff finishes eating before hiding the food bowl.
    /// </summary>
    /// <param name="delay">seconds to wait before hiding the bowl</param>
    /// <returns>coroutine enumerator for Unity</returns>
    private IEnumerator HideBowlLater(float delay)
    {
        // Wait for the eating duration to finish, then hide the bowl
        yield return new WaitForSeconds(delay);
        HideBowl();
    }

    /// <summary>
    /// Waits briefly after playtime before hiding the editor test ball.
    /// </summary>
    /// <param name="delay">seconds to wait before hiding the test ball</param>
    /// <returns>coroutine enumerator for Unity</returns>
    private IEnumerator HideEditorToyLater(float delay)
    {
        // Wait briefly before clearing the test ball if no real AR card is visible
        yield return new WaitForSeconds(delay);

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

    /// <summary>
    /// Makes Hufflepuff do two excited hops when playing with the toy ball.
    /// </summary>
    /// <returns>coroutine enumerator for Unity</returns>
    private IEnumerator HopRoutine()
    {
        if (dog != null)
        {
            playing = true;

            float floorY = dog.transform.position.y;
            float duration = 0.7f;
            float elapsed = 0f;

            // Move Hufflepuff up and down twice using a sine wave
            while (elapsed < duration && dog != null)
            {
                elapsed += Time.deltaTime;
                float hop = Mathf.Abs(Mathf.Sin((elapsed / duration) * Mathf.PI * 2f)) * 0.14f;
                Vector3 pos = dog.transform.position;
                dog.transform.position = new Vector3(pos.x, floorY + hop, pos.z);
                yield return null;
            }

            // Snap Hufflepuff back onto the floor height once the hops finish
            if (dog != null)
            {
                Vector3 pos = dog.transform.position;
                dog.transform.position = new Vector3(pos.x, floorY, pos.z);
            }

            playing = false;
        }
    }
}