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
    public GameObject treatPrefab;

    [Header("HUDPanel UI")]
    public TextMeshProUGUI levelText;          // e.g. "Level 1"
    public TextMeshProUGUI xpText;             // e.g. "15 / 30 XP"
    public Slider xpSlider;
    public TextMeshProUGUI instructionText;
    public GameObject feedbackPill;            // The coral pill object
    public TextMeshProUGUI feedbackText;       // Text inside the coral pill
    public GameObject careButtonsGroup;        // The bottom cream Care card

    [Header("GraduationPanel UI")]
    public GameObject graduationPanel;
    public TMP_InputField pledgeInput;

    private DogBehaviour activeDog;
    private GameObject activeTreat;

    private bool hasSpawnedDog = false;
    private bool hasSpottedTreat = false;
    private bool isTreatVisible = false;
    private float treatEatCooldown = 0f;

    private int dogLevel = 1;
    private int currentXP = 0;
    private int xpPerLevel = 30;
    private bool isBathing = false;
    private float walkTimer = 0f;
    private float feedbackHideTimer = 0f;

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
        ResetExperienceUI();
    }

    private void OnImagesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> args)
    {
        if (FirebaseManager.Instance != null && !FirebaseManager.Instance.hudPanel.activeInHierarchy)
            return;

        foreach (var img in args.added) HandleImage(img);
        foreach (var img in args.updated) HandleImage(img);
        foreach (var kvp in args.removed)
        {
            if (kvp.Value != null && kvp.Value.referenceImage.name == "Treat_Card")
                HideTreat();
        }
    }

    private void HandleImage(ARTrackedImage img)
    {
        // 1. DOG HOUSE BROCHURE -> Spawns Hufflepuff upright once, then lets him follow you
        if (img.referenceImage.name == "Brochure_Card" && img.trackingState == TrackingState.Tracking && !hasSpawnedDog)
        {
            SpawnDogAt(img.transform.position);
        }

        // 2. TREAT CARD -> Awareness (+5) & Proximity Interaction (+5)
        if (img.referenceImage.name == "Treat_Card" && treatPrefab != null)
        {
            if (img.trackingState == TrackingState.Tracking)
            {
                if (activeTreat == null)
                    activeTreat = Instantiate(treatPrefab, img.transform.position, img.transform.rotation);
                else
                {
                    activeTreat.SetActive(true);
                    activeTreat.transform.SetPositionAndRotation(img.transform.position, img.transform.rotation);
                }

                isTreatVisible = true;
                HandleTreatAwareness();
            }
            else
            {
                HideTreat();
            }
        }
    }

    private void HideTreat()
    {
        isTreatVisible = false;
        hasSpottedTreat = false;
        if (activeTreat != null) activeTreat.SetActive(false);
    }

    // Object Awareness (+5 ITD): Dog notices the Treat Card the moment it enters view
    private void HandleTreatAwareness()
    {
        if (!hasSpawnedDog || activeDog == null || hasSpottedTreat || dogLevel >= 3) return;

        hasSpottedTreat = true;
        LookDogAt(activeTreat.transform.position);
        PlaySFX(activeDog.barkSound);
        ShowFeedback($"{dogName} spotted a treat! Bring it closer!");
    }

    private void SpawnDogAt(Vector3 spawnPos)
    {
        hasSpawnedDog = true;
        GameObject spawned = Instantiate(dogPrefab, spawnPos, Quaternion.identity);
        activeDog = spawned.GetComponent<DogBehaviour>();

        if (Camera.main != null)
            LookDogAt(Camera.main.transform.position);

        if (careButtonsGroup != null) careButtonsGroup.SetActive(true);
        if (instructionText != null)
            instructionText.text = $"{dogName} is here! Walk around, feed, or bathe your pup to reach Level 3.";

        if (FirebaseManager.Instance != null)
            FirebaseManager.Instance.AddGlobalSelection();

        UpdateHUD();
    }

    private void Update()
    {
        // Auto-hide coral feedback pill after 3 seconds
        if (feedbackHideTimer > 0f)
        {
            feedbackHideTimer -= Time.deltaTime;
            if (feedbackHideTimer <= 0f && feedbackPill != null)
                feedbackPill.SetActive(false);
        }

        if (treatEatCooldown > 0f)
            treatEatCooldown -= Time.deltaTime;

        // UNITY EDITOR TEST SHORTCUTS (Space = Spawn, W = Walk, T = Treat Card)
        if (Keyboard.current != null && FirebaseManager.Instance != null && FirebaseManager.Instance.hudPanel.activeInHierarchy)
        {
            if (!hasSpawnedDog && Keyboard.current.spaceKey.wasPressedThisFrame && Camera.main != null)
            {
                Vector3 inFront = Camera.main.transform.position + Camera.main.transform.forward * 2.0f + Vector3.down * 0.5f;
                SpawnDogAt(inFront);
            }
            else if (hasSpawnedDog && dogLevel < 3)
            {
                if (Keyboard.current.wKey.wasPressedThisFrame)
                    AddXP(10, "Great walk!");

                if (Keyboard.current.tKey.wasPressedThisFrame)
                {
                    if (!hasSpottedTreat)
                    {
                        hasSpottedTreat = true;
                        PlaySFX(activeDog.barkSound);
                        ShowFeedback($"{dogName} spotted a treat! Bring it closer!");
                    }
                    else
                    {
                        OnTreatCardTouchedDog(activeDog.transform.position + activeDog.transform.forward * 0.2f);
                        hasSpottedTreat = false;
                    }
                }
            }
        }

        if (!hasSpawnedDog || activeDog == null || dogLevel >= 3) return;

        // Object-to-Object Proximity Check (+5 ITD) — backup in case colliders don't overlap
        if (isTreatVisible && activeTreat != null && treatEatCooldown <= 0f)
        {
            float treatDist = Vector3.Distance(activeDog.transform.position, activeTreat.transform.position);
            if (treatDist < 0.35f)
                OnTreatCardTouchedDog(activeTreat.transform.position);
        }

        HandleDogWalking();
        HandleDogBathing();
    }

    private void HandleDogWalking()
    {
        if (Camera.main == null) return;

        // Keep Hufflepuff standing still during his shower animation
        if (isBathing)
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
            if (walkTimer >= 2.0f)
            {
                walkTimer = 0f;
                AddXP(5, "Great walk!");
            }
        }
        else
        {
            if (activeDog.animator != null) activeDog.animator.SetBool("isWalking", false);
        }
    }

    private void HandleDogBathing()
    {
        if (!isBathing || Pointer.current == null) return;

        if (Pointer.current.press.isPressed && Pointer.current.delta.ReadValue().magnitude > 8f)
        {
            StopBathingState();
            if (activeDog.heartParticles != null) activeDog.heartParticles.Play();
            PlaySFX(activeDog.barkSound);
            AddXP(15, "Squeaky clean!");
        }
    }

    private void StopBathingState()
    {
        isBathing = false;
        if (activeDog != null)
        {
            if (activeDog.animator != null) activeDog.animator.SetBool("isBathing", false);
            if (activeDog.bubbleParticles != null) activeDog.bubbleParticles.Stop();
        }
    }

    // Hook to Feed button
    public void FeedDog()
    {
        if (activeDog == null || dogLevel >= 3) return;
        StopBathingState();
        if (activeDog.animator != null) activeDog.animator.SetTrigger("doEat");
        if (activeDog.heartParticles != null) activeDog.heartParticles.Play();
        PlaySFX(activeDog.barkSound);
        AddXP(15, "Yum!");
    }

    // Triggered by Treat Card proximity or DogBehaviour.OnTriggerEnter
    public void OnTreatCardTouchedDog(Vector3 treatPos)
    {
        if (activeDog == null || treatEatCooldown > 0f || dogLevel >= 3) return;

        treatEatCooldown = 4.0f;
        StopBathingState();
        LookDogAt(treatPos);
        if (activeDog.animator != null) activeDog.animator.SetTrigger("doEat");
        if (activeDog.heartParticles != null) activeDog.heartParticles.Play();
        PlaySFX(activeDog.barkSound);
        AddXP(15, "Treat card snack!");
    }

    // Hook to Bathe button
    public void StartBath()
    {
        if (activeDog == null || dogLevel >= 3) return;
        isBathing = true;
        if (activeDog.animator != null)
        {
            activeDog.animator.SetBool("isWalking", false);
            activeDog.animator.SetBool("isBathing", true);
        }
        if (activeDog.bubbleParticles != null) activeDog.bubbleParticles.Play();
        ShowFeedback($"Swipe across screen to scrub {dogName}!");
    }

    private void AddXP(int baseAmount, string actionLabel)
    {
        int multiplier = (FirebaseManager.Instance != null && FirebaseManager.Instance.isDoubleXPActive) ? 2 : 1;
        int gained = baseAmount * multiplier;
        currentXP += gained;

        string boostTag = multiplier == 2 ? " (2X)" : "";
        ShowFeedback($"{actionLabel} +{gained} XP{boostTag}");

        if (currentXP >= xpPerLevel)
        {
            dogLevel++;
            currentXP = 0;
            PlaySFX(activeDog.levelUpSound);

            if (FirebaseManager.Instance != null)
                FirebaseManager.Instance.SaveDogLevel(dogLevel);

            if (dogLevel >= 3)
            {
                StopBathingState();
                if (activeDog != null && activeDog.animator != null)
                    activeDog.animator.SetBool("isWalking", false);

                if (graduationPanel != null) graduationPanel.SetActive(true);
                if (careButtonsGroup != null) careButtonsGroup.SetActive(false);
                if (instructionText != null)
                    instructionText.text = $"Graduated! {dogName} reached Level 3!";
            }
        }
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
        if (pledgeInput != null && FirebaseManager.Instance != null)
        {
            FirebaseManager.Instance.SavePledge(pledgeInput.text);
            pledgeInput.text = "";
        }

        if (activeDog != null) Destroy(activeDog.gameObject);
        HideTreat();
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
        hasSpottedTreat = false;
        isTreatVisible = false;
        dogLevel = 1;
        currentXP = 0;
        isBathing = false;

        if (careButtonsGroup != null) careButtonsGroup.SetActive(false);
        if (graduationPanel != null) graduationPanel.SetActive(false);
        if (feedbackPill != null) feedbackPill.SetActive(false);
        if (instructionText != null)
            instructionText.text = $"Place the Dog House Brochure on the floor and scan it to meet {dogName}!";

        UpdateHUD();
    }
}