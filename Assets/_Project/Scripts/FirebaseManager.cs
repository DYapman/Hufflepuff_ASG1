using UnityEngine;
using Firebase;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;
using TMPro;

public class FirebaseManager : MonoBehaviour
{
    public static FirebaseManager Instance;

    [Header("Login Screen UI")]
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

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        if (authStatusText != null)
            authStatusText.text = "Connecting to shelter database...";

        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            if (task.Result == DependencyStatus.Available)
            {
                auth = FirebaseAuth.DefaultInstance;
                dbRef = FirebaseDatabase.DefaultInstance.RootReference;
                isFirebaseReady = true;
                authStatusText.text = "Ready! Sign in or tap Guest Mode.";
                ListenToShelterData();
            }
            else
            {
                authStatusText.text = "Offline fallback ready — tap Guest Mode!";
            }
        });
    }

    private void ListenToShelterData()
    {
        dbRef.Child("dogs/kopi/selectedCount").ValueChanged += (sender, args) =>
        {
            if (args.Snapshot != null && args.Snapshot.Value != null)
            {
                int.TryParse(args.Snapshot.Value.ToString(), out currentSelectedCount);
                if (globalAdoptersText != null)
                    globalAdoptersText.text = $"Chosen by {currentSelectedCount} adopters!";
            }
        };

        dbRef.Child("dogs/kopi/doubleXP").ValueChanged += (sender, args) =>
        {
            if (args.Snapshot != null && args.Snapshot.Value != null)
            {
                bool.TryParse(args.Snapshot.Value.ToString(), out isDoubleXPActive);
                if (ARPetManager.Instance != null)
                    ARPetManager.Instance.ShowFeedback(isDoubleXPActive ? "2X XP BOOST ACTIVE!" : "Normal XP Mode");
            }
        };
    }

    public void LoginWithEmail()
    {
        if (!isFirebaseReady) { EnterGameOffline(); return; }

        if (string.IsNullOrEmpty(emailInput.text) || string.IsNullOrEmpty(passwordInput.text))
        {
            authStatusText.text = "Please type both your email and password!";
            return;
        }

        authStatusText.text = "Logging in...";
        auth.SignInWithEmailAndPasswordAsync(emailInput.text, passwordInput.text).ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled)
            {
                authStatusText.text = "Wrong email/password! Try again or use Guest Mode.";
                return;
            }
            EnterGameOnline();
        });
    }

    public void RegisterWithEmail()
    {
        if (!isFirebaseReady) { EnterGameOffline(); return; }

        if (passwordInput.text.Length < 6)
        {
            authStatusText.text = "Password needs at least 6 characters!";
            return;
        }

        authStatusText.text = "Creating account...";
        auth.CreateUserWithEmailAndPasswordAsync(emailInput.text, passwordInput.text).ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled)
            {
                authStatusText.text = "Sign up failed! That email may already exist.";
                return;
            }
            EnterGameOnline();
        });
    }

    public void PlayAsGuest()
    {
        if (!isFirebaseReady) { EnterGameOffline(); return; }

        authStatusText.text = "Joining as Guest...";
        auth.SignInAnonymouslyAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled)
                EnterGameOffline();
            else
                EnterGameOnline();
        });
    }

    private void EnterGameOnline()
    {
        startPanel.SetActive(false);
        hudPanel.SetActive(true);
    }

    private void EnterGameOffline()
    {
        authStatusText.text = "Running in Offline Mode!";
        startPanel.SetActive(false);
        hudPanel.SetActive(true);
    }

    public void AddGlobalSelection()
    {
        if (isFirebaseReady && dbRef != null)
            dbRef.Child("dogs/kopi/selectedCount").SetValueAsync(currentSelectedCount + 1);
    }

    public void SaveDogLevel(int newLevel)
    {
        if (isFirebaseReady && dbRef != null)
            dbRef.Child("dogs/kopi/globalLevel").SetValueAsync(newLevel);
    }

    public void SavePledge(string pledgeMessage)
    {
        if (isFirebaseReady && dbRef != null && !string.IsNullOrEmpty(pledgeMessage))
        {
            string key = dbRef.Child("pledges").Push().Key;
            string userEmail = (auth != null && auth.CurrentUser != null && !string.IsNullOrEmpty(auth.CurrentUser.Email))
                ? auth.CurrentUser.Email : "Guest Adopter";

            dbRef.Child("pledges").Child(key).Child("user").SetValueAsync(userEmail);
            dbRef.Child("pledges").Child(key).Child("message").SetValueAsync(pledgeMessage);
        }
    }
}