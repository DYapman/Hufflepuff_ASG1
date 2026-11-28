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
    public string dogDbKey = "Hufflepuff";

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
    private DatabaseReference dbRef;
    private bool isFirebaseReady = false;
    private int currentSelectedCount = 0;

    // Thread-safe flags so Android UI updates always run on the main thread
    private bool adoptersUiDirty = false;
    private bool boostUiDirty = false;

    // Colors matched to your Hufflepuff UI palette
    private readonly Color normalStatusColor = new Color32(110, 75, 70, 255);  // Warm Espresso
    private readonly Color errorStatusColor = new Color32(217, 80, 63, 255);   // Terracotta Red (#D9503F)

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        SetStatus("Connecting to shelter database...", false);

        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            if (task.Result == DependencyStatus.Available)
            {
                auth = FirebaseAuth.DefaultInstance;
                dbRef = FirebaseDatabase.DefaultInstance.RootReference;
                isFirebaseReady = true;
                SetStatus("Sign in to save your pup's progress", false);
                ListenToShelterData();
            }
            else
            {
                SetStatus("Offline mode ready — tap Play as guest!", true);
            }
        });
    }

    private void Update()
    {
        if (adoptersUiDirty)
        {
            adoptersUiDirty = false;
            if (globalAdoptersText != null)
                globalAdoptersText.text = $"Chosen by {currentSelectedCount} adopters!";
        }

        if (boostUiDirty)
        {
            boostUiDirty = false;
            if (ARPetManager.Instance != null)
                ARPetManager.Instance.ShowFeedback(isDoubleXPActive ? "2X XP BOOST ACTIVE!" : "Normal XP Mode");
        }
    }

    private void ListenToShelterData()
    {
        dbRef.Child($"dogs/{dogDbKey}/selectedCount").ValueChanged += (sender, args) =>
        {
            if (args.DatabaseError != null) return;
            if (args.Snapshot != null && args.Snapshot.Value != null)
            {
                int.TryParse(args.Snapshot.Value.ToString(), out currentSelectedCount);
                adoptersUiDirty = true;
            }
        };

        dbRef.Child($"dogs/{dogDbKey}/doubleXP").ValueChanged += (sender, args) =>
        {
            if (args.DatabaseError != null) return;
            if (args.Snapshot != null && args.Snapshot.Value != null)
            {
                bool.TryParse(args.Snapshot.Value.ToString(), out isDoubleXPActive);
                boostUiDirty = true;
            }
        };
    }

    // Hook to Log in button
    public void LoginWithEmail()
    {
        if (!isFirebaseReady) { EnterGameOffline("Database unreachable — continuing in Offline Mode."); return; }

        string email = emailInput != null ? emailInput.text.Trim() : "";
        string pass = passwordInput != null ? passwordInput.text : "";

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(pass))
        {
            SetStatus("Please enter both your email and password.", true);
            return;
        }

        SetStatus("Signing in...", false);
        auth.SignInWithEmailAndPasswordAsync(email, pass).ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled)
            {
                SetStatus(GetFriendlyAuthError(task.Exception, isLogin: true), true);
                return;
            }
            EnterGameOnline();
        });
    }

    // Hook to Register button
    public void RegisterWithEmail()
    {
        if (!isFirebaseReady) { EnterGameOffline("Database unreachable — continuing in Offline Mode."); return; }

        string email = emailInput != null ? emailInput.text.Trim() : "";
        string pass = passwordInput != null ? passwordInput.text : "";

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(pass))
        {
            SetStatus("Please enter an email and password to register.", true);
            return;
        }

        if (pass.Length < 6)
        {
            SetStatus("Password must be at least 6 characters long.", true);
            return;
        }

        SetStatus("Creating your account...", false);
        auth.CreateUserWithEmailAndPasswordAsync(email, pass).ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled)
            {
                SetStatus(GetFriendlyAuthError(task.Exception, isLogin: false), true);
                return;
            }
            EnterGameOnline();
        });
    }

    // Hook to Play as guest button (Seamless Fallback!)
    public void PlayAsGuest()
    {
        if (!isFirebaseReady || Application.internetReachability == NetworkReachability.NotReachable)
        {
            EnterGameOffline("No internet detected — playing in Offline Mode!");
            return;
        }

        SetStatus("Joining as guest...", false);
        auth.SignInAnonymouslyAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled)
                EnterGameOffline("Auth unavailable — switched smoothly to Offline Mode!");
            else
                EnterGameOnline();
        });
    }

    private string GetFriendlyAuthError(System.AggregateException exception, bool isLogin)
    {
        if (exception != null && exception.GetBaseException() is FirebaseException fbEx)
        {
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
                    return "Password is too weak — use at least 6 characters.";
                case AuthError.EmailAlreadyInUse:
                    return "An account with this email already exists. Try Log in!";
                case AuthError.UserNotFound:
                    return "No account found with that email. Try Register!";
                case AuthError.WrongPassword:
                    return "Incorrect password. Please try again.";
                case AuthError.NetworkRequestFailed:
                    return "No internet connection — tap Play as guest for Offline Mode!";
                case AuthError.TooManyRequests:
                    return "Too many attempts. Wait a moment or tap Play as guest.";
            }
        }
        return isLogin
            ? "Invalid email or password. Please check and try again."
            : "Could not create account. Check your email or try Play as guest.";
    }

    private void SetStatus(string message, bool isError)
    {
        if (authStatusText == null) return;
        authStatusText.text = message;
        authStatusText.color = isError ? errorStatusColor : normalStatusColor;
    }

    private void EnterGameOnline()
    {
        SetStatus("Sign in to save your pup's progress", false);
        startPanel.SetActive(false);
        hudPanel.SetActive(true);
    }

    private void EnterGameOffline(string reason)
    {
        SetStatus(reason, false);
        startPanel.SetActive(false);
        hudPanel.SetActive(true);
        if (ARPetManager.Instance != null)
            ARPetManager.Instance.ShowFeedback("Offline Mode Active");
    }

    public void AddGlobalSelection()
    {
        if (isFirebaseReady && dbRef != null && auth != null && auth.CurrentUser != null)
            dbRef.Child($"dogs/{dogDbKey}/selectedCount").SetValueAsync(currentSelectedCount + 1);
    }

    public void SaveDogLevel(int newLevel)
    {
        if (isFirebaseReady && dbRef != null && auth != null && auth.CurrentUser != null)
            dbRef.Child($"dogs/{dogDbKey}/globalLevel").SetValueAsync(newLevel);
    }

    public void SavePledge(string pledgeMessage)
    {
        if (!isFirebaseReady || dbRef == null || auth == null || auth.CurrentUser == null) return;

        string cleanMsg = string.IsNullOrWhiteSpace(pledgeMessage)
            ? "Cheering for Hufflepuff to find a forever home!"
            : pledgeMessage.Trim();

        string key = dbRef.Child("pledges").Push().Key;
        string userEmail = !string.IsNullOrEmpty(auth.CurrentUser.Email)
            ? auth.CurrentUser.Email
            : "Guest Adopter";

        // Atomic write so Firebase .validate rule passes on the first try
        Dictionary<string, object> pledgeData = new Dictionary<string, object>
        {
            { "user", userEmail },
            { "message", cleanMsg },
            { "timestamp", ServerValue.Timestamp }
        };

        dbRef.Child("pledges").Child(key).SetValueAsync(pledgeData);
    }
}