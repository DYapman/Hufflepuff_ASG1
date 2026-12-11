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
        // Runs once on startup to check Firebase dependencies and hook up live database listeners
        SetStatus("Connecting...", false);

        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            // ContinueWithOnMainThread runs this once the async call finishes, back on Unity's main thread so UI is safe to touch
            if (task.Result == DependencyStatus.Available)
            {
                auth = FirebaseAuth.DefaultInstance;
                db = FirebaseDatabase.DefaultInstance.RootReference;
                ready = true;

                SetStatus("Sign in to save your pup's progress", false);

                // ValueChanged fires whenever these paths change in Realtime Database
                db.Child("dogs/" + dogDbKey + "/selectedCount").ValueChanged += OnSelectedCountChanged;
                db.Child("dogs/" + dogDbKey + "/doubleXP").ValueChanged += OnDoubleXPChanged;
            }
            else
            {
                SetStatus("Offline! Play as guest!", true);
            }
        });
    }

    private void Update()
    {
        // Runs every frame, OnSelectedCountChanged and OnDoubleXPChanged set these flags
        // and this is where the UI actually gets refreshed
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
    /// Email sign-in button, falls back offline if Firebase isn't ready
    /// </summary>
    public void LoginWithEmail()
    {
        if (!ready)
        {
            // Firebase never finished connecting
            EnterOffline("Database unreachable. Continuing in Offline Mode.");
            return;
        }

        string email = emailInput != null ? emailInput.text.Trim() : "";
        string pass = passwordInput != null ? passwordInput.text : "";

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(pass))
        {
            SetStatus("Please enter your email and password.", true);
            return;
        }

        SetStatus("Signing in...", false);

        auth.SignInWithEmailAndPasswordAsync(email, pass).ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled)
            {
                string msg = GetAuthError(task.Exception, "Invalid email or password. Please check and try again.");
                SetStatus(msg, true);
                return;
            }

            // signed in, now fetch the saved level and XP before opening the HUD
            LoadUserProgress();
        });
    }

    /// <summary>
    /// New account signup, seeds a Level 1 save and falls back offline if needed
    /// </summary>
    public void RegisterWithEmail()
    {
        if (!ready)
        {
            EnterOffline("Database unreachable. Continuing in Offline Mode.");
            return;
        }

        string email = emailInput != null ? emailInput.text.Trim() : "";
        string pass = passwordInput != null ? passwordInput.text : "";

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(pass))
        {
            SetStatus("Please enter an email and password to register.", true);
            return;
        }

        if (pass.Length < 6)
        {
            // Firebase email auth requires passwords of at least 6 characters
            SetStatus("Password must be at least 6 characters long.", true);
            return;
        }

        SetStatus("Creating your account...", false);

        auth.CreateUserWithEmailAndPasswordAsync(email, pass).ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled)
            {
                string msg = GetAuthError(task.Exception, "Could not create account. Check your email or try Play as guest.");
                SetStatus(msg, true);
                return;
            }

            // create the new player's save record first, then open the game at level 1 with 0 XP
            SaveUserProgress(1, 0);
            EnterOnline(1, 0, false);
        });
    }

    /// <summary>
    /// Anonymous sign-in with automatic offline fallback
    /// </summary>
    public void PlayAsGuest()
    {
        if (!ready || Application.internetReachability == NetworkReachability.NotReachable)
        {
            // skip auth when Firebase isn't ready or the device has no network
            EnterOffline("No internet detected. Playing in Offline Mode");
            return;
        }

        SetStatus("Joining as guest...", false);

        auth.SignInAnonymouslyAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled)
            {
                EnterOffline("Auth unavailable. Offline Mode");
                return;
            }

            EnterOnline(1, 0, false);
        });
    }

    /// <summary>
    /// Writes level and XP under the signed-in user, skips guests
    /// </summary>
    public void SaveUserProgress(int level, int xp)
    {
        if (!HasSignedInUser() || auth.CurrentUser.IsAnonymous)
        {
            // guest sessions are never saved to the database
            return;
        }

        string uid = auth.CurrentUser.UserId;
        string userEmail = !string.IsNullOrEmpty(auth.CurrentUser.Email) ? auth.CurrentUser.Email : "Adopter";

        Dictionary<string, object> userData = new Dictionary<string, object>();
        userData["email"] = userEmail;
        userData["dogKey"] = dogDbKey;
        userData["dogLevel"] = level;
        userData["currentXP"] = xp;
        // ServerValue Timestamp tells Firebase to stamp its own server time on write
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
    /// Called by ARPetManager when the dog spawns to bump the adopter count, skips guests
    /// </summary>
    public void AddGlobalSelection()
    {
        if (!HasSignedInUser() || auth.CurrentUser.IsAnonymous)
        {
            // offline, not signed in or anonymous guest
            return;
        }

        db.Child("dogs/" + dogDbKey + "/selectedCount").SetValueAsync(selectedCount + 1);
    }

    /// <summary>
    /// Pushes the latest level to the shared dog record after a level-up
    /// </summary>
    public void SaveDogLevel(int newLevel)
    {
        if (!HasSignedInUser())
        {
            return;
        }

        db.Child("dogs/" + dogDbKey + "/globalLevel").SetValueAsync(newLevel);
    }

    /// <summary>
    /// Stores a graduation pledge under pledges, uses a default line if blank
    /// </summary>
    public void SavePledge(string pledgeMessage)
    {
        if (!HasSignedInUser())
        {
            return;
        }

        string cleanMsg = !string.IsNullOrWhiteSpace(pledgeMessage)
            ? pledgeMessage.Trim()
            : "Wonderful dog game!";

        // Push generates a unique key so each pledge gets its own child node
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
        // Reads the updated adopter count and raises the flag Update checks
        if (args.DatabaseError != null || args.Snapshot == null || args.Snapshot.Value == null)
        {
            // skip failed reads or missing database nodes
            return;
        }

        // TryParse leaves the out variable at 0 if the stored value isn't a valid number
        int.TryParse(args.Snapshot.Value.ToString(), out selectedCount);
        updateAdoptersText = true;
    }

    private void OnDoubleXPChanged(object sender, ValueChangedEventArgs args)
    {
        // Reads the dashboard 2X boost toggle and raises the flag Update checks
        if (args.DatabaseError != null || args.Snapshot == null || args.Snapshot.Value == null)
        {
            return;
        }

        bool.TryParse(args.Snapshot.Value.ToString(), out isDoubleXPActive);
        updateBoostText = true;
    }

    private void LoadUserProgress()
    {
        // Refreshes the auth token before reading users/<uid> so Android RTDB has the signed-in user
        if (!HasSignedInUser())
        {
            EnterOnline(1, 0, false);
            return;
        }

        string uid = auth.CurrentUser.UserId;
        SetStatus("Loading your saved progress...", false);

        auth.CurrentUser.TokenAsync(false).ContinueWithOnMainThread(task =>
        {
            FetchUserSave(uid);
        });
    }

    private void FetchUserSave(string uid)
    {
        // Fetches users/<uid> once, parses saved level and XP, then switches to HUDPanel
        db.Child("users").Child(uid).GetValueAsync().ContinueWithOnMainThread(task =>
        {
            int savedLevel = 1;
            int savedXP = 0;
            bool foundSave = false;

            if (task.IsFaulted || task.IsCanceled)
            {
                Debug.LogWarning("Could not load user save: " + task.Exception);
                EnterOnline(1, 0, false);

                if (ARPetManager.Instance != null)
                {
                    ARPetManager.Instance.ShowFeedback("Could not load save - check DB rules");
                }

                return;
            }

            if (task.Result != null && task.Result.Exists)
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

                // a failed TryParse sets savedLevel to 0, so keep it at 1 or above
                if (savedLevel < 1)
                {
                    savedLevel = 1;
                }

                if (savedXP < 0)
                {
                    savedXP = 0;
                }
            }

            // skip the welcome back banner if they're still at level 1 with 0 XP
            bool returning = foundSave && (savedLevel > 1 || savedXP > 0);
            EnterOnline(savedLevel, savedXP, returning);
        });
    }

    /// <summary>
    /// Turns an auth exception into text for the login screen
    /// </summary>
    private string GetAuthError(AggregateException exception, string fallback)
    {
        if (exception == null)
        {
            return fallback;
        }

        // GetBaseException unwraps the Task's AggregateException to reach the underlying error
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
                return "Password is too weak. Use at least 6 characters.";
            case AuthError.EmailAlreadyInUse:
                return "An account with this email already exists. Try Log in!";
            case AuthError.UserNotFound:
                return "No account found with that email. Try Register!";
            case AuthError.WrongPassword:
                return "Incorrect password. Please try again.";
            case AuthError.NetworkRequestFailed:
                return "No internet connection. Play as guest for Offline Mode!";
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
        // Resets the login status text, swaps panels and passes loaded stats to ARPetManager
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
        // Opens HUDPanel at level 1 without Firebase and shows the offline banner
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