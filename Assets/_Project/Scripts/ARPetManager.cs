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

    [Header("HUDPanel UI")]
    public TextMeshProUGUI levelText;          // e.g. "Level 1"
    public TextMeshProUGUI xpText;             // e.g. "15 / 30 XP"
    public Slider xpSlider;
    public TextMeshProUGUI instructionText;
    public GameObject feedbackPill;            // The coral pill object
    public TextMeshProUGUI feedbackText;       // Text inside the coral pill
    public GameObject careButtonsGroup;        // The bottom cream Care card

    [Header("Bath Swipe Bubbles UI")]
    public RectTransform bubbleArea;           // Empty box in middle of HUDPanel
    public GameObject bubbleUIPrefab;          // UI Image prefab with your bubble sprite
    public int bubblesToPop = 6;               // How many bubbles to swipe off
    public AudioClip bubblePopSound;           // Optional pop sound

    [Header("GraduationPanel UI")]
    public GameObject graduationPanel;
    public TMP_InputField pledgeInput;

    private DogBehaviour activeDog;
    private GameObject activeToy;

    private bool hasSpawnedDog = false;
    private bool hasSpottedToy = false;
    private bool isToyVisible = false;
    private bool isPlayingWithToy = false;
    private float toyPlayCooldown = 0f;

    private int dogLevel = 1;
    private int currentXP = 0;
    private int xpPerLevel = 30;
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

        // 2. TOY CARD -> Awareness (+5) & Play Interaction (+5)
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
        hasSpottedToy = false;
        if (activeToy != null) activeToy.SetActive(false);
    }

    // Object Awareness (+5 ITD): Dog notices the Toy Card the moment it enters view
    private void HandleToyAwareness()
    {
        if (!hasSpawnedDog || activeDog == null || hasSpottedToy || dogLevel >= 3) return;

        hasSpottedToy = true;
        LookDogAt(activeToy.transform.position);
        PlaySFX(activeDog.barkSound);
        ShowFeedback($"{dogName} spotted a toy! Bring it closer to play!");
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
            instructionText.text = $"{dogName} is here! Walk, play with a toy, feed, or bathe to reach Level 3.";

        if (FirebaseManager.Instance != null)
            FirebaseManager.Instance.AddGlobalSelection();

        UpdateHUD();
    }

    private void Update()
    {
        // Auto-hide coral feedback pill after 3 seconds (stays visible while bathing so you see bubble count)
        if (feedbackHideTimer > 0f && !isBathing)
        {
            feedbackHideTimer -= Time.deltaTime;
            if (feedbackHideTimer <= 0f && feedbackPill != null)
                feedbackPill.SetActive(false);
        }

        if (toyPlayCooldown > 0f)
            toyPlayCooldown -= Time.deltaTime;

        // UNITY EDITOR TEST SHORTCUTS (Space = Spawn, W = Walk, T = Toy Card)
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
                    if (!hasSpottedToy)
                    {
                        hasSpottedToy = true;
                        PlaySFX(activeDog.barkSound);
                        ShowFeedback($"{dogName} spotted a toy! Bring it closer to play!");
                    }
                    else
                    {
                        OnToyCardTouchedDog(activeDog.transform.position + activeDog.transform.forward * 0.25f);
                        hasSpottedToy = false;
                    }
                }
            }
        }

        if (!hasSpawnedDog || activeDog == null || dogLevel >= 3) return;

        // Object-to-Object Proximity Check (+5 ITD)
        if (isToyVisible && activeToy != null && toyPlayCooldown <= 0f)
        {
            float toyDist = Vector3.Distance(activeDog.transform.position, activeToy.transform.position);
            if (toyDist < 0.40f)
                OnToyCardTouchedDog(activeToy.transform.position);
        }

        HandleDogWalking();
        HandleDogBathing();
    }

    private void HandleDogWalking()
    {
        if (Camera.main == null) return;

        // Stand still while bathing or doing a playful toy hop
        if (isBathing || isPlayingWithToy)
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

    // Interactive Bubble Swipe Bath System
    private void HandleDogBathing()
    {
        if (!isBathing) return;

        // Gently float the UI bubble sprites so they feel alive
        for (int i = 0; i < activeBubbles.Count; i++)
        {
            ActiveBubble b = activeBubbles[i];
            if (b.rect == null) continue;
            float bobY = Mathf.Sin(Time.time * 3.0f + b.phase) * 12f;
            float bobX = Mathf.Cos(Time.time * 2.0f + b.phase) * 6f;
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
                        ShowFeedback($"Pop! {activeBubbles.Count} bubbles left!");
                    else
                        FinishBath();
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

        float halfW = bubbleArea.rect.width > 80f ? bubbleArea.rect.width * 0.38f : 220f;
        float halfH = bubbleArea.rect.height > 80f ? bubbleArea.rect.height * 0.38f : 240f;

        for (int i = 0; i < bubblesToPop; i++)
        {
            GameObject bObj = Instantiate(bubbleUIPrefab, bubbleArea);
            RectTransform rt = bObj.GetComponent<RectTransform>();
            if (rt == null) continue;

            // Scatter bubbles nicely around the middle of the screen
            Vector2 pos = new Vector2(Random.Range(-halfW, halfW), Random.Range(-halfH, halfH));
            rt.anchoredPosition = pos;

            float randScale = Random.Range(0.75f, 1.25f);
            rt.localScale = new Vector3(randScale, randScale, 1f);

            activeBubbles.Add(new ActiveBubble
            {
                rect = rt,
                basePos = pos,
                phase = Random.Range(0f, Mathf.PI * 2f)
            });
        }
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
    }

    private void FinishBath()
    {
        StopBathingState();
        if (activeDog.heartParticles != null) activeDog.heartParticles.Play();
        PlaySFX(activeDog.barkSound);
        AddXP(15, "Squeaky clean!");
    }

    private void StopBathingState()
    {
        isBathing = false;
        ClearBathBubbles();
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

    // Triggered by Toy Card proximity or DogBehaviour.OnTriggerEnter
    public void OnToyCardTouchedDog(Vector3 toyPos)
    {
        if (activeDog == null || toyPlayCooldown > 0f || dogLevel >= 3) return;

        toyPlayCooldown = 4.0f;
        StopBathingState();
        LookDogAt(toyPos);
        if (activeDog.heartParticles != null) activeDog.heartParticles.Play();
        PlaySFX(activeDog.barkSound);
        StartCoroutine(PlayfulHopRoutine());
        AddXP(15, "Playtime!");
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
        if (activeDog == null || dogLevel >= 3) return;
        isBathing = true;
        if (activeDog.animator != null)
        {
            activeDog.animator.SetBool("isWalking", false);
            activeDog.animator.SetBool("isBathing", true);
        }
        if (activeDog.bubbleParticles != null) activeDog.bubbleParticles.Play();

        SpawnBathBubbles();
        ShowFeedback(activeBubbles.Count > 0
            ? $"Swipe the {activeBubbles.Count} bubbles to wash {dogName}!"
            : $"Swipe across screen to scrub {dogName}!");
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
        StopAllCoroutines();
        isPlayingWithToy = false;

        if (pledgeInput != null && FirebaseManager.Instance != null)
        {
            FirebaseManager.Instance.SavePledge(pledgeInput.text);
            pledgeInput.text = "";
        }

        if (activeDog != null) Destroy(activeDog.gameObject);
        HideToy();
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
        isPlayingWithToy = false;
        dogLevel = 1;
        currentXP = 0;
        StopBathingState();

        if (careButtonsGroup != null) careButtonsGroup.SetActive(false);
        if (graduationPanel != null) graduationPanel.SetActive(false);
        if (feedbackPill != null) feedbackPill.SetActive(false);
        if (instructionText != null)
            instructionText.text = $"Place the Dog House Brochure on the floor and scan it to meet {dogName}!";

        UpdateHUD();
    }
}