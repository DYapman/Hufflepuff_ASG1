/*
 * Hufflepuff
 * Darryl Yap & Raenyssa Lim Wan Rui
 * DDA x ITD ASG1
 *
 * Firebasemanager.cs
 */

using System;
using System.Collections.Generic;
using UnityEngine;
using Firebase;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;
using TMPro;

public class FirebaseManager : MonoBehaviour
{
    public static FirebaseManager Instance;

    [Header("Dog Database Key (matches Firebase)")]
    public string dogDbKey = "hufflepuff";

    [Header("StartPanel UI")]
    public TMP_InputField emailInput;
    public TMP_InputField passwordInput;
    public TextMeshProUGUI authStatusText;
    public TextMeshProUGUI globalAdoptersText;

    [Header("Screens")]
    public GameObject startPanel;
    public GameObject hudPanel;

    [Header("Live Boost From Web Dashboard")]
    public bool isDoubleXPActive = false;

    private FirebaseAuth auth;
    private DatabaseReference db;
    private bool ready = false;
    private int selectedCount = 0;

    private bool updateAdoptersText = false;
    private bool updateBoostText = false;

    private Color normalColor = new Color32(110, 75, 70, 255);
    private Color errorColor = new Color32(217, 80, 63, 255);

    private void Awake()
    {
        // Runs when the scene loads, ARPetManager finds this script through Instance
        Instance = this;
    }

    private void Start()
    {
        // Runs once on startup to verify Firebase dependencies and attach live database listeners
        SetStatus("Connecting to shelter database...", false);

        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            // runs once the async check finishes, back on Unity's main thread so UI is safe to touch
            if (task.Result == DependencyStatus.Available)
            {
                auth = FirebaseAuth.DefaultInstance;
                db = FirebaseDatabase.DefaultInstance.RootReference;
                ready = true;

                SetStatus("Sign in to save your pup's progress", false);

                // live listeners for the adopter counter and the web dashboard 2X XP toggle
                db.Child("dogs/" + dogDbKey + "/selectedCount").ValueChanged += OnSelectedCountChanged;
                db.Child("dogs/" + dogDbKey + "/doubleXP").ValueChanged += OnDoubleXPChanged;
            }
            else
            {
                // Firebase isn't available on this device, tell the player to use guest mode
                SetStatus("Offline mode ready - tap Play as guest!", true);
            }
        });
    }

    private void Update()
    {
        // Runs every frame, Firebase fires ValueChanged off the main thread and UI can only be touched on it
        // so OnSelectedCountChanged and OnDoubleXPChanged set these flags and Update does the actual refresh
        if (updateAdoptersText)
        {
            updateAdoptersText = false;

            if (globalAdoptersText != null)
            {
                globalAdoptersText.text = "Chosen by " + selectedCount + " adopters!";
            }
        }

        if (updateBoostText)
        {
            updateBoostText = false;

            if (ARPetManager.Instance != null)
            {
                string msg = isDoubleXPActive ? "2X XP BOOST ACTIVE!" : "Normal XP Mode";
                ARPetManager.Instance.ShowFeedback(msg);
            }
        }
    }

    /// <summary>
    /// Signs in an email account then loads saved progress, falls back offline if Firebase isn't ready
    /// </summary>
    public void LoginWithEmail()
    {
        // Checks Firebase readiness and inputs, signs in asynchronously, then loads the player's save
        if (!ready)
        {
            // database never finished connecting, continue offline instead of blocking play
            EnterOffline("Database unreachable - continuing in Offline Mode.");
            return;
        }

        string email = emailInput != null ? emailInput.text.Trim() : "";
        string pass = passwordInput != null ? passwordInput.text : "";

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(pass))
        {
            // stop before calling Firebase if either box is blank
            SetStatus("Please enter both your email and password.", true);
            return;
        }

        SetStatus("Signing in...", false);

        auth.SignInWithEmailAndPasswordAsync(email, pass).ContinueWithOnMainThread(task =>
        {
            // runs back on the main thread when sign-in completes
            if (task.IsFaulted || task.IsCanceled)
            {
                string msg = GetAuthError(task.Exception, "Invalid email or password. Please check and try again.");
                SetStatus(msg, true);
                return;
            }

            // signed in, now fetch this account's saved level and XP before opening the HUD
            LoadUserProgress();
        });
    }

    /// <summary>
    /// Creates a new email account and seeds a fresh save, falls back offline if Firebase isn't ready
    /// </summary>
    public void RegisterWithEmail()
    {
        // Validates the form, creates the Firebase auth account, seeds a Level 1 save, then opens the HUD
        if (!ready)
        {
            // database isn't ready, drop into offline mode
            EnterOffline("Database unreachable - continuing in Offline Mode.");
            return;
        }

        string email = emailInput != null ? emailInput.text.Trim() : "";
        string pass = passwordInput != null ? passwordInput.text : "";

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(pass))
        {
            // block empty submits
            SetStatus("Please enter an email and password to register.", true);
            return;
        }

        if (pass.Length < 6)
        {
            // Firebase email auth requires at least 6 characters
            SetStatus("Password must be at least 6 characters long.", true);
            return;
        }

        SetStatus("Creating your account...", false);

        auth.CreateUserWithEmailAndPasswordAsync(email, pass).ContinueWithOnMainThread(task =>
        {
            // runs back on the main thread when account creation finishes
            if (task.IsFaulted || task.IsCanceled)
            {
                string msg = GetAuthError(task.Exception, "Could not create account. Check your email or try Play as guest.");
                SetStatus(msg, true);
                return;
            }

            // seed the new player's save record first, then open the game at Level 1 with 0 XP
            SaveUserProgress(1, 0);
            EnterOnline(1, 0, false);
        });
    }

    /// <summary>
    /// Anonymous sign-in with automatic offline fallback if disconnected
    /// </summary>
    public void PlayAsGuest()
    {
        // Checks connectivity first, then signs in anonymously or falls back to offline mode
        if (!ready || Application.internetReachability == NetworkReachability.NotReachable)
        {
            // no Firebase or no network, skip auth and start offline
            EnterOffline("No internet detected - playing in Offline Mode!");
            return;
        }

        SetStatus("Joining as guest...", false);

        auth.SignInAnonymouslyAsync().ContinueWithOnMainThread(task =>
        {
            // runs back on the main thread once anonymous auth completes
            if (task.IsFaulted || task.IsCanceled)
            {
                // anonymous auth failed, still let the player enter offline
                EnterOffline("Auth unavailable - switched smoothly to Offline Mode!");
                return;
            }

            EnterOnline(1, 0, false);
        });
    }

    /// <summary>
    /// Per-account save called by ARPetManager on XP updates and restarts, skips guests
    /// </summary>
    public void SaveUserProgress(int level, int xp)
    {
        // Packs the signed-in account's level and XP into a dictionary and writes it under users/<uid>
        if (!HasSignedInUser() || auth.CurrentUser.IsAnonymous)
        {
            // no signed-in user, or guest session which is never saved to the database
            return;
        }

        string uid = auth.CurrentUser.UserId;
        string userEmail = !string.IsNullOrEmpty(auth.CurrentUser.Email) ? auth.CurrentUser.Email : "Adopter";

        Dictionary<string, object> userData = new Dictionary<string, object>();
        userData["email"] = userEmail;
        userData["dogKey"] = dogDbKey;
        userData["dogLevel"] = level;
        userData["currentXP"] = xp;
        // ServerValue.Timestamp tells Firebase to fill in its own server time
        userData["lastPlayed"] = ServerValue.Timestamp;

        db.Child("users").Child(uid).SetValueAsync(userData).ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted)
            {
                Debug.LogError("Failed to save progress: " + task.Exception);
            }
        });
    }

    /// <summary>
    /// Global adopter counter bump called by ARPetManager when the dog spawns
    /// </summary>
    public void AddGlobalSelection()
    {
        if (!HasSignedInUser())
        {
            // offline or not signed in
            return;
        }

        db.Child("dogs/" + dogDbKey + "/selectedCount").SetValueAsync(selectedCount + 1);
    }

    /// <summary>
    /// Updates the shared dog level in Firebase when ARPetManager levels up
    /// </summary>
    public void SaveDogLevel(int newLevel)
    {
        if (!HasSignedInUser())
        {
            // offline or not signed in
            return;
        }

        db.Child("dogs/" + dogDbKey + "/globalLevel").SetValueAsync(newLevel);
    }

    /// <summary>
    /// Pushes a graduation pledge to Firebase, uses a default cheering line if blank
    /// </summary>
    public void SavePledge(string pledgeMessage)
    {
        // Generates a unique key under pledges and writes the pledge record
        if (!HasSignedInUser())
        {
            // offline or not signed in
            return;
        }

        string cleanMsg = !string.IsNullOrWhiteSpace(pledgeMessage)
            ? pledgeMessage.Trim()
            : "Cheering for Hufflepuff to find a forever home!";

        // Push generates a unique key so each pledge gets its own entry
        string key = db.Child("pledges").Push().Key;
        string userEmail = !string.IsNullOrEmpty(auth.CurrentUser.Email) ? auth.CurrentUser.Email : "Guest Adopter";

        // pledge record written under pledges/<key>
        Dictionary<string, object> pledgeData = new Dictionary<string, object>();
        pledgeData["user"] = userEmail;
        pledgeData["message"] = cleanMsg;
        pledgeData["timestamp"] = ServerValue.Timestamp;

        db.Child("pledges").Child(key).SetValueAsync(pledgeData);
    }

    private void OnSelectedCountChanged(object sender, ValueChangedEventArgs args)
    {
        // Firebase fires this off the main thread, parse the new count and set the flag Update reads
        if (args.DatabaseError != null || args.Snapshot == null || args.Snapshot.Value == null)
        {
            // ignore failed reads or missing database nodes
            return;
        }

        int.TryParse(args.Snapshot.Value.ToString(), out selectedCount);
        updateAdoptersText = true;
    }

    private void OnDoubleXPChanged(object sender, ValueChangedEventArgs args)
    {
        // Firebase fires this off the main thread, store the boost flag and signal Update to show the banner
        if (args.DatabaseError != null || args.Snapshot == null || args.Snapshot.Value == null)
        {
            // ignore failed reads or missing database nodes
            return;
        }

        bool.TryParse(args.Snapshot.Value.ToString(), out isDoubleXPActive);
        updateBoostText = true;
    }

    private void LoadUserProgress()
    {
        // Reads users/<uid> once, parses saved level and XP, then switches to HUDPanel
        if (!HasSignedInUser())
        {
            // no signed-in user available, open at Level 1
            EnterOnline(1, 0, false);
            return;
        }

        string uid = auth.CurrentUser.UserId;
        SetStatus("Loading your saved progress...", false);

        db.Child("users").Child(uid).GetValueAsync().ContinueWithOnMainThread(task =>
        {
            // runs back on the main thread with the database snapshot
            int savedLevel = 1;
            int savedXP = 0;
            bool foundSave = false;

            if (task.IsFaulted || task.IsCanceled)
            {
                Debug.LogWarning("Could not load user save: " + task.Exception);
            }
            else if (task.Result != null && task.Result.Exists)
            {
                if (task.Result.Child("dogLevel").Value != null)
                {
                    int.TryParse(task.Result.Child("dogLevel").Value.ToString(), out savedLevel);
                    foundSave = true;
                }

                if (task.Result.Child("currentXP").Value != null)
                {
                    int.TryParse(task.Result.Child("currentXP").Value.ToString(), out savedXP);
                }

                // guard against out-of-range numbers stored in the database
                if (savedLevel < 1)
                {
                    savedLevel = 1;
                }

                if (savedXP < 0)
                {
                    savedXP = 0;
                }
            }

            // only show the welcome back banner if they already gained some XP or levels
            bool returning = foundSave && (savedLevel > 1 || savedXP > 0);
            EnterOnline(savedLevel, savedXP, returning);
        });
    }

    /// <summary>
    /// Turns an auth exception into text for the login screen
    /// </summary>
    private string GetAuthError(AggregateException exception, string fallback)
    {
        // Unwraps the Task's AggregateException and maps Firebase's AuthError code to a status string
        if (exception == null)
        {
            // no exception attached to the task
            return fallback;
        }

        FirebaseException fbEx = exception.GetBaseException() as FirebaseException;
        if (fbEx == null)
        {
            // not a Firebase error, so there's no error code to read
            return fallback;
        }

        AuthError errorCode = (AuthError)fbEx.ErrorCode;

        switch (errorCode)
        {
            case AuthError.InvalidEmail:
                return "That doesn't look like a valid email address.";
            case AuthError.MissingEmail:
                return "Please enter your email address.";
            case AuthError.MissingPassword:
                return "Please enter your password.";
            case AuthError.WeakPassword:
                return "Password is too weak - use at least 6 characters.";
            case AuthError.EmailAlreadyInUse:
                return "An account with this email already exists. Try Log in!";
            case AuthError.UserNotFound:
                return "No account found with that email. Try Register!";
            case AuthError.WrongPassword:
                return "Incorrect password. Please try again.";
            case AuthError.NetworkRequestFailed:
                return "No internet connection - tap Play as guest for Offline Mode!";
            case AuthError.TooManyRequests:
                return "Too many attempts. Wait a moment or tap Play as guest.";
            default:
                return fallback;
        }
    }

    private void SetStatus(string message, bool isError)
    {
        if (authStatusText == null)
        {
            return;
        }

        authStatusText.text = message;
        authStatusText.color = isError ? errorColor : normalColor;
    }

    private void EnterOnline(int savedLevel, int savedXP, bool returning)
    {
        // Resets the login status text, switches panels, then hands loaded stats to ARPetManager
        SetStatus("Sign in to save your pup's progress", false);
        startPanel.SetActive(false);
        hudPanel.SetActive(true);

        if (ARPetManager.Instance != null)
        {
            ARPetManager.Instance.ApplyLoadedProgress(savedLevel, savedXP, returning);
        }
    }

    private void EnterOffline(string reason)
    {
        // Opens the HUD at Level 1 without Firebase and shows the offline banner
        SetStatus(reason, false);
        startPanel.SetActive(false);
        hudPanel.SetActive(true);

        if (ARPetManager.Instance != null)
        {
            ARPetManager.Instance.ApplyLoadedProgress(1, 0, false);
            ARPetManager.Instance.ShowFeedback("Offline Mode Active");
        }
    }

    private bool HasSignedInUser()
    {
        return ready && db != null && auth != null && auth.CurrentUser != null;
    }
}