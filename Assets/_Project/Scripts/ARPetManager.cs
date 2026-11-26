using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using TMPro;

public class ARPetManager : MonoBehaviour
{
    public static ARPetManager Instance;

    [Header("AR Manager (Drag XR Origin Here)")]
    public ARTrackedImageManager trackedImageManager;

    [Header("3D Prefabs")]
    public GameObject dogPrefab;
    public GameObject treatPrefab; // Optional (leave empty if only using 1 card)

    [Header("HUD UI Elements")]
    public TextMeshProUGUI instructionText;
    public TextMeshProUGUI levelText;
    public TextMeshProUGUI feedbackText;
    public Slider xpSlider;
    public GameObject careButtonsGroup; // Holds Feed & Bathe buttons

    [Header("Clear End Screen UI")]
    public GameObject graduationPanel;
    public TMP_InputField pledgeInput;

    private DogBehaviour activeDog;
    private GameObject activeTreat;

    private bool hasSpawnedDog = false;
    private int dogLevel = 1;
    private int currentXP = 0;
    private int xpPerLevel = 30;
    private bool isBathing = false;
    private float walkTimer = 0f;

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
        foreach (var img in args.added) HandleImage(img);
        foreach (var img in args.updated) HandleImage(img);
    }

    private void HandleImage(ARTrackedImage img)
    {
        // Only scan once player has passed the Start/Login screen
        if (FirebaseManager.Instance != null && !FirebaseManager.Instance.hudPanel.activeInHierarchy)
            return;

        if (img.trackingState != TrackingState.Tracking) return;

        // 1. DOG HOUSE BROCHURE -> Spawns the dog upright once, then lets it follow you!
        if (img.referenceImage.name == "Brochure_Card" && !hasSpawnedDog)
        {
            SpawnDogAt(img.transform.position);
        }

        // 2. OPTIONAL TREAT CARD -> Spawns a 3D treat
        if (img.referenceImage.name == "Treat_Card" && treatPrefab != null)
        {
            if (activeTreat == null)
                activeTreat = Instantiate(treatPrefab, img.transform.position, img.transform.rotation);
            else
                activeTreat.transform.SetPositionAndRotation(img.transform.position, img.transform.rotation);
        }
    }

    private void SpawnDogAt(Vector3 spawnPos)
    {
        hasSpawnedDog = true;
        GameObject spawned = Instantiate(dogPrefab, spawnPos, Quaternion.identity);
        activeDog = spawned.GetComponent<DogBehaviour>();

        if (Camera.main != null)
        {
            Vector3 lookAtCam = new Vector3(Camera.main.transform.position.x, spawned.transform.position.y, Camera.main.transform.position.z);
            spawned.transform.LookAt(lookAtCam);
        }

        careButtonsGroup.SetActive(true);
        instructionText.text = "Kopi is out! Walk around, Feed, or Bathe to reach Level 3!";

        if (FirebaseManager.Instance != null)
            FirebaseManager.Instance.AddGlobalSelection();

        UpdateHUD();
    }

    private void Update()
    {
        // UNITY EDITOR TEST SHORTCUT: Press SPACE to spawn dog without a camera, press W to simulate walking!
        if (Keyboard.current != null && FirebaseManager.Instance != null && FirebaseManager.Instance.hudPanel.activeInHierarchy)
        {
            if (!hasSpawnedDog && Keyboard.current.spaceKey.wasPressedThisFrame && Camera.main != null)
            {
                Vector3 inFront = Camera.main.transform.position + Camera.main.transform.forward * 2.0f + Vector3.down * 0.5f;
                SpawnDogAt(inFront);
            }
            if (hasSpawnedDog && Keyboard.current.wKey.wasPressedThisFrame)
            {
                AddXP(10, "Walked Kopi! +XP");
            }
        }

        if (!hasSpawnedDog || activeDog == null) return;

        HandleDogWalking();
        HandleDogBathing();
    }

    private void HandleDogWalking()
    {
        if (Camera.main == null) return;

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
                AddXP(5, "Great walk! +XP");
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

        // Drag finger (or mouse in Editor) across the screen to scrub bubbles off!
        if (Pointer.current.press.isPressed && Pointer.current.delta.ReadValue().magnitude > 8f)
        {
            isBathing = false;
            if (activeDog.bubbleParticles != null) activeDog.bubbleParticles.Stop();
            if (activeDog.heartParticles != null) activeDog.heartParticles.Play();
            PlaySFX(activeDog.barkSound);
            AddXP(15, "Squeaky clean! +XP");
        }
    }

    public void FeedDog()
    {
        if (activeDog == null) return;
        if (activeDog.animator != null) activeDog.animator.SetTrigger("doEat");
        if (activeDog.heartParticles != null) activeDog.heartParticles.Play();
        PlaySFX(activeDog.barkSound);
        AddXP(15, "Yummy meal! +XP");
    }

    public void OnTreatCardTouchedDog(Vector3 treatPos)
    {
        if (activeDog == null) return;
        Vector3 lookTarget = new Vector3(treatPos.x, activeDog.transform.position.y, treatPos.z);
        activeDog.transform.LookAt(lookTarget);
        FeedDog();
        ShowFeedback("Treat Card Detected! Bonus Snack!");
    }

    public void StartBath()
    {
        if (activeDog == null) return;
        isBathing = true;
        if (activeDog.bubbleParticles != null) activeDog.bubbleParticles.Play();
        ShowFeedback("Swipe your finger on screen to scrub Kopi!");
    }

    private void AddXP(int baseAmount, string message)
    {
        int multiplier = (FirebaseManager.Instance != null && FirebaseManager.Instance.isDoubleXPActive) ? 2 : 1;
        currentXP += baseAmount * multiplier;
        ShowFeedback(multiplier == 2 ? $"{message} (2X BOOST!)" : message);

        if (currentXP >= xpPerLevel)
        {
            dogLevel++;
            currentXP = 0;
            PlaySFX(activeDog.levelUpSound);

            if (FirebaseManager.Instance != null)
                FirebaseManager.Instance.SaveDogLevel(dogLevel);

            if (dogLevel >= 3)
            {
                graduationPanel.SetActive(true);
                careButtonsGroup.SetActive(false);
                instructionText.text = "Congratulations! Kopi reached Level 3!";
            }
        }
        UpdateHUD();
    }

    private void PlaySFX(AudioClip clip)
    {
        if (activeDog != null && activeDog.audioSource != null && clip != null)
            activeDog.audioSource.PlayOneShot(clip);
    }

    public void ShowFeedback(string msg)
    {
        if (feedbackText != null) feedbackText.text = msg;
    }

    private void UpdateHUD()
    {
        if (levelText != null) levelText.text = $"Kopi — Level {dogLevel} / 3";
        if (xpSlider != null) xpSlider.value = (float)currentXP / xpPerLevel;
    }

    public void SubmitPledgeAndRestart()
    {
        if (pledgeInput != null && FirebaseManager.Instance != null)
            FirebaseManager.Instance.SavePledge(pledgeInput.text);

        if (activeDog != null) Destroy(activeDog.gameObject);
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
        dogLevel = 1;
        currentXP = 0;
        isBathing = false;
        careButtonsGroup.SetActive(false);
        graduationPanel.SetActive(false);
        instructionText.text = "Put the Dog House Brochure on the floor and scan it!";
        feedbackText.text = "";
        UpdateHUD();
    }
}