using System;
using System.Collections.Generic;
using UnityEngine;
using Firebase;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;
using TMPro;

/// <summary>
/// Handles Firebase login, registration, guest fallback, and realtime database syncing.
/// </summary>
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

    /// <summary>
    /// Marks when the adopter counter needs a UI refresh on the main thread.
    /// </summary>
    private bool updateAdoptersText = false;

    /// <summary>
    /// Marks when the 2X XP boost banner needs a UI refresh on the main thread.
    /// </summary>
    private bool updateBoostText = false;

    private Color normalColor = new Color32(110, 75, 70, 255);
    private Color errorColor = new Color32(217, 80, 63, 255);

    /// <summary>
    /// Stores the shared instance of this script when the scene loads.
    /// </summary>
    private void Awake()
    {
        // Save a reference to this script so other scripts can call it easily
        Instance = this;
    }

    /// <summary>
    /// Initializes Firebase and starts listening for live shelter data updates.
    /// </summary>
    private void Start()
    {
        // Show a connecting message while Firebase starts up
        if (authStatusText != null)
        {
            authStatusText.text = "Connecting to shelter database...";
            authStatusText.color = normalColor;
        }

        // Check if Firebase dependencies are available on this device
        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            if (task.Result == DependencyStatus.Available)
            {
                // Grab the default Firebase auth and database instances
                auth = FirebaseAuth.DefaultInstance;
                db = FirebaseDatabase.DefaultInstance.RootReference;
                ready = true;

                // Tell the player they can sign in now
                if (authStatusText != null)
                {
                    authStatusText.text = "Sign in to save your pup's progress";
                    authStatusText.color = normalColor;
                }

                // Listen for live updates to the total adopter count
                db.Child("dogs/" + dogDbKey + "/selectedCount").ValueChanged += (sender, args) =>
                {
                    if (args.DatabaseError == null)
                    {
                        if (args.Snapshot != null && args.Snapshot.Value != null)
                        {
                            // Store the new count and let Update refresh the UI safely on the main thread
                            int.TryParse(args.Snapshot.Value.ToString(), out selectedCount);
                            updateAdoptersText = true;
                        }
                    }
                };

                // Listen for live 2X XP boost toggles from the web dashboard
                db.Child("dogs/" + dogDbKey + "/doubleXP").ValueChanged += (sender, args) =>
                {
                    if (args.DatabaseError == null)
                    {
                        if (args.Snapshot != null && args.Snapshot.Value != null)
                        {
                            // Store the boost state and let Update show the banner on the main thread
                            bool.TryParse(args.Snapshot.Value.ToString(), out isDoubleXPActive);
                            updateBoostText = true;
                        }
                    }
                };
            }
            else
            {
                // Let the player know they can still play offline as a guest
                if (authStatusText != null)
                {
                    authStatusText.text = "Offline mode ready — tap Play as guest!";
                    authStatusText.color = errorColor;
                }
            }
        });
    }

    /// <summary>
    /// Applies pending Firebase UI updates on the Unity main thread.
    /// </summary>
    private void Update()
    {
        // Update the adopter count text when Firebase sends a new value
        if (updateAdoptersText)
        {
            updateAdoptersText = false;

            if (globalAdoptersText != null)
            {
                globalAdoptersText.text = "Chosen by " + selectedCount + " adopters!";
            }
        }

        // Show a feedback message when the web dashboard toggles 2X XP
        if (updateBoostText)
        {
            updateBoostText = false;

            if (ARPetManager.Instance != null)
            {
                if (isDoubleXPActive)
                {
                    ARPetManager.Instance.ShowFeedback("2X XP BOOST ACTIVE!");
                }
                else
                {
                    ARPetManager.Instance.ShowFeedback("Normal XP Mode");
                }
            }
        }
    }

    /// <summary>
    /// Signs in an existing email account and loads their saved pet progress.
    /// </summary>
    public void LoginWithEmail()
    {
        // Switch straight to offline mode if Firebase is not ready
        if (!ready)
        {
            if (authStatusText != null)
            {
                authStatusText.text = "Database unreachable — continuing in Offline Mode.";
                authStatusText.color = normalColor;
            }

            // Open the game HUD in offline mode
            startPanel.SetActive(false);
            hudPanel.SetActive(true);

            if (ARPetManager.Instance != null)
            {
                ARPetManager.Instance.ApplyLoadedProgress(1, 0, false);
                ARPetManager.Instance.ShowFeedback("Offline Mode Active");
            }
        }
        else
        {
            // Read the email typed into the input field
            string email = "";
            if (emailInput != null)
            {
                email = emailInput.text.Trim();
            }

            // Read the password typed into the input field
            string pass = "";
            if (passwordInput != null)
            {
                pass = passwordInput.text;
            }

            // Make sure both fields were filled in before calling Firebase
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(pass))
            {
                if (authStatusText != null)
                {
                    authStatusText.text = "Please enter both your email and password.";
                    authStatusText.color = errorColor;
                }
            }
            else
            {
                // Show signing-in feedback
                if (authStatusText != null)
                {
                    authStatusText.text = "Signing in...";
                    authStatusText.color = normalColor;
                }

                // Sign in using Firebase Authentication
                auth.SignInWithEmailAndPasswordAsync(email, pass).ContinueWithOnMainThread(signInTask =>
                {
                    if (signInTask.IsFaulted || signInTask.IsCanceled)
                    {
                        // Convert the Firebase auth error into a friendly message for the player
                        string msg = "Invalid email or password. Please check and try again.";

                        if (signInTask.Exception != null)
                        {
                            Exception baseEx = signInTask.Exception.GetBaseException();
                            if (baseEx is FirebaseException)
                            {
                                FirebaseException fbEx = (FirebaseException)baseEx;
                                AuthError errorCode = (AuthError)fbEx.ErrorCode;

                                if (errorCode == AuthError.InvalidEmail)
                                {
                                    msg = "That doesn't look like a valid email address.";
                                }
                                else if (errorCode == AuthError.MissingEmail)
                                {
                                    msg = "Please enter your email address.";
                                }
                                else if (errorCode == AuthError.MissingPassword)
                                {
                                    msg = "Please enter your password.";
                                }
                                else if (errorCode == AuthError.WeakPassword)
                                {
                                    msg = "Password is too weak — use at least 6 characters.";
                                }
                                else if (errorCode == AuthError.EmailAlreadyInUse)
                                {
                                    msg = "An account with this email already exists. Try Log in!";
                                }
                                else if (errorCode == AuthError.UserNotFound)
                                {
                                    msg = "No account found with that email. Try Register!";
                                }
                                else if (errorCode == AuthError.WrongPassword)
                                {
                                    msg = "Incorrect password. Please try again.";
                                }
                                else if (errorCode == AuthError.NetworkRequestFailed)
                                {
                                    msg = "No internet connection — tap Play as guest for Offline Mode!";
                                }
                                else if (errorCode == AuthError.TooManyRequests)
                                {
                                    msg = "Too many attempts. Wait a moment or tap Play as guest.";
                                }
                            }
                        }

                        // Display the error message on the login panel
                        if (authStatusText != null)
                        {
                            authStatusText.text = msg;
                            authStatusText.color = errorColor;
                        }
                    }
                    else
                    {
                        // Load this player's saved level and XP before opening the HUD
                        if (ready && db != null && auth != null && auth.CurrentUser != null)
                        {
                            string uid = auth.CurrentUser.UserId;

                            if (authStatusText != null)
                            {
                                authStatusText.text = "Loading your saved progress...";
                                authStatusText.color = normalColor;
                            }

                            // Fetch the player's save node from Firebase
                            db.Child("users").Child(uid).GetValueAsync().ContinueWithOnMainThread(loadTask =>
                            {
                                int savedLevel = 1;
                                int savedXP = 0;
                                bool foundSave = false;

                                if (loadTask.IsFaulted || loadTask.IsCanceled)
                                {
                                    Debug.LogWarning("Could not load user save (check Firebase Rules for 'users'): " + loadTask.Exception);
                                }
                                else
                                {
                                    if (loadTask.Result != null && loadTask.Result.Exists)
                                    {
                                        // Read saved dog level if present
                                        if (loadTask.Result.Child("dogLevel").Value != null)
                                        {
                                            int.TryParse(loadTask.Result.Child("dogLevel").Value.ToString(), out savedLevel);
                                            foundSave = true;
                                        }

                                        // Read saved XP if present
                                        if (loadTask.Result.Child("currentXP").Value != null)
                                        {
                                            int.TryParse(loadTask.Result.Child("currentXP").Value.ToString(), out savedXP);
                                        }

                                        // Keep loaded numbers from going below minimum values
                                        if (savedLevel < 1)
                                        {
                                            savedLevel = 1;
                                        }

                                        if (savedXP < 0)
                                        {
                                            savedXP = 0;
                                        }
                                    }
                                }

                                // Reset the login label and switch to the game HUD
                                if (authStatusText != null)
                                {
                                    authStatusText.text = "Sign in to save your pup's progress";
                                    authStatusText.color = normalColor;
                                }

                                startPanel.SetActive(false);
                                hudPanel.SetActive(true);

                                // Pass the loaded level and XP to the pet script
                                if (ARPetManager.Instance != null)
                                {
                                    bool returning = foundSave && (savedLevel > 1 || savedXP > 0);
                                    ARPetManager.Instance.ApplyLoadedProgress(savedLevel, savedXP, returning);
                                }
                            });
                        }
                        else
                        {
                            // Open the HUD at Level 1 if no user object is available
                            if (authStatusText != null)
                            {
                                authStatusText.text = "Sign in to save your pup's progress";
                                authStatusText.color = normalColor;
                            }

                            startPanel.SetActive(false);
                            hudPanel.SetActive(true);

                            if (ARPetManager.Instance != null)
                            {
                                ARPetManager.Instance.ApplyLoadedProgress(1, 0, false);
                            }
                        }
                    }
                });
            }
        }
    }

    /// <summary>
    /// Creates a new email account and starts a fresh saved game.
    /// </summary>
    public void RegisterWithEmail()
    {
        // Switch straight to offline mode if Firebase is not ready
        if (!ready)
        {
            if (authStatusText != null)
            {
                authStatusText.text = "Database unreachable — continuing in Offline Mode.";
                authStatusText.color = normalColor;
            }

            // Open the game HUD in offline mode
            startPanel.SetActive(false);
            hudPanel.SetActive(true);

            if (ARPetManager.Instance != null)
            {
                ARPetManager.Instance.ApplyLoadedProgress(1, 0, false);
                ARPetManager.Instance.ShowFeedback("Offline Mode Active");
            }
        }
        else
        {
            // Read the email typed into the input field
            string email = "";
            if (emailInput != null)
            {
                email = emailInput.text.Trim();
            }

            // Read the password typed into the input field
            string pass = "";
            if (passwordInput != null)
            {
                pass = passwordInput.text;
            }

            // Check that both fields are filled and the password has at least 6 characters
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(pass))
            {
                if (authStatusText != null)
                {
                    authStatusText.text = "Please enter an email and password to register.";
                    authStatusText.color = errorColor;
                }
            }
            else if (pass.Length < 6)
            {
                if (authStatusText != null)
                {
                    authStatusText.text = "Password must be at least 6 characters long.";
                    authStatusText.color = errorColor;
                }
            }
            else
            {
                // Show account creation status
                if (authStatusText != null)
                {
                    authStatusText.text = "Creating your account...";
                    authStatusText.color = normalColor;
                }

                // Create the account in Firebase Authentication
                auth.CreateUserWithEmailAndPasswordAsync(email, pass).ContinueWithOnMainThread(regTask =>
                {
                    if (regTask.IsFaulted || regTask.IsCanceled)
                    {
                        // Convert the Firebase auth error into a friendly message for the player
                        string msg = "Could not create account. Check your email or try Play as guest.";

                        if (regTask.Exception != null)
                        {
                            Exception baseEx = regTask.Exception.GetBaseException();
                            if (baseEx is FirebaseException)
                            {
                                FirebaseException fbEx = (FirebaseException)baseEx;
                                AuthError errorCode = (AuthError)fbEx.ErrorCode;

                                if (errorCode == AuthError.InvalidEmail)
                                {
                                    msg = "That doesn't look like a valid email address.";
                                }
                                else if (errorCode == AuthError.MissingEmail)
                                {
                                    msg = "Please enter your email address.";
                                }
                                else if (errorCode == AuthError.MissingPassword)
                                {
                                    msg = "Please enter your password.";
                                }
                                else if (errorCode == AuthError.WeakPassword)
                                {
                                    msg = "Password is too weak — use at least 6 characters.";
                                }
                                else if (errorCode == AuthError.EmailAlreadyInUse)
                                {
                                    msg = "An account with this email already exists. Try Log in!";
                                }
                                else if (errorCode == AuthError.UserNotFound)
                                {
                                    msg = "No account found with that email. Try Register!";
                                }
                                else if (errorCode == AuthError.WrongPassword)
                                {
                                    msg = "Incorrect password. Please try again.";
                                }
                                else if (errorCode == AuthError.NetworkRequestFailed)
                                {
                                    msg = "No internet connection — tap Play as guest for Offline Mode!";
                                }
                                else if (errorCode == AuthError.TooManyRequests)
                                {
                                    msg = "Too many attempts. Wait a moment or tap Play as guest.";
                                }
                            }
                        }

                        // Display the error message on the login panel
                        if (authStatusText != null)
                        {
                            authStatusText.text = msg;
                            authStatusText.color = errorColor;
                        }
                    }
                    else
                    {
                        // Create the first save record for this brand new account
                        SaveUserProgress(1, 0);

                        // Reset the login label and open the HUD at Level 1
                        if (authStatusText != null)
                        {
                            authStatusText.text = "Sign in to save your pup's progress";
                            authStatusText.color = normalColor;
                        }

                        startPanel.SetActive(false);
                        hudPanel.SetActive(true);

                        if (ARPetManager.Instance != null)
                        {
                            ARPetManager.Instance.ApplyLoadedProgress(1, 0, false);
                        }
                    }
                });
            }
        }
    }

    /// <summary>
    /// Joins as an anonymous guest or falls back to offline mode when disconnected.
    /// </summary>
    public void PlayAsGuest()
    {
        // Fall back to offline mode right away if there is no internet or Firebase is not ready
        if (!ready || Application.internetReachability == NetworkReachability.NotReachable)
        {
            if (authStatusText != null)
            {
                authStatusText.text = "No internet detected — playing in Offline Mode!";
                authStatusText.color = normalColor;
            }

            // Open the game HUD in offline mode
            startPanel.SetActive(false);
            hudPanel.SetActive(true);

            if (ARPetManager.Instance != null)
            {
                ARPetManager.Instance.ApplyLoadedProgress(1, 0, false);
                ARPetManager.Instance.ShowFeedback("Offline Mode Active");
            }
        }
        else
        {
            // Show joining status while signing in anonymously
            if (authStatusText != null)
            {
                authStatusText.text = "Joining as guest...";
                authStatusText.color = normalColor;
            }

            // Sign in anonymously so guest pledges and stats still sync when online
            auth.SignInAnonymouslyAsync().ContinueWithOnMainThread(guestTask =>
            {
                if (guestTask.IsFaulted || guestTask.IsCanceled)
                {
                    // Switch smoothly into offline mode if anonymous sign-in fails
                    if (authStatusText != null)
                    {
                        authStatusText.text = "Auth unavailable — switched smoothly to Offline Mode!";
                        authStatusText.color = normalColor;
                    }

                    startPanel.SetActive(false);
                    hudPanel.SetActive(true);

                    if (ARPetManager.Instance != null)
                    {
                        ARPetManager.Instance.ApplyLoadedProgress(1, 0, false);
                        ARPetManager.Instance.ShowFeedback("Offline Mode Active");
                    }
                }
                else
                {
                    // Open the HUD for the guest session
                    if (authStatusText != null)
                    {
                        authStatusText.text = "Sign in to save your pup's progress";
                        authStatusText.color = normalColor;
                    }

                    startPanel.SetActive(false);
                    hudPanel.SetActive(true);

                    if (ARPetManager.Instance != null)
                    {
                        ARPetManager.Instance.ApplyLoadedProgress(1, 0, false);
                    }
                }
            });
        }
    }

    /// <summary>
    /// Saves the signed-in player's personal level and XP to Firebase.
    /// </summary>
    /// <param name="level">current pet level to save</param>
    /// <param name="xp">current XP amount to save</param>
    public void SaveUserProgress(int level, int xp)
    {
        // Only save progress for signed-in email accounts so guest runs stay temporary
        if (ready && db != null && auth != null && auth.CurrentUser != null)
        {
            if (!auth.CurrentUser.IsAnonymous)
            {
                string uid = auth.CurrentUser.UserId;
                string userEmail = "Adopter";

                if (!string.IsNullOrEmpty(auth.CurrentUser.Email))
                {
                    userEmail = auth.CurrentUser.Email;
                }

                // Put the player's progress fields into a dictionary for Firebase
                Dictionary<string, object> userData = new Dictionary<string, object>();
                userData["email"] = userEmail;
                userData["dogKey"] = dogDbKey;
                userData["dogLevel"] = level;
                userData["currentXP"] = xp;
                userData["lastPlayed"] = ServerValue.Timestamp;

                // Write the data under users/{uid}
                db.Child("users").Child(uid).SetValueAsync(userData).ContinueWithOnMainThread(saveTask =>
                {
                    if (saveTask.IsFaulted)
                    {
                        Debug.LogError("Failed to save user progress (check Firebase Rules for 'users'): " + saveTask.Exception);
                    }
                });
            }
        }
    }

    /// <summary>
    /// Increments the global adopter selection counter in Firebase.
    /// </summary>
    public void AddGlobalSelection()
    {
        // Write the incremented count if Firebase and a signed-in user are ready
        if (ready && db != null && auth != null && auth.CurrentUser != null)
        {
            db.Child("dogs/" + dogDbKey + "/selectedCount").SetValueAsync(selectedCount + 1);
        }
    }

    /// <summary>
    /// Updates Hufflepuff's global level for the web dashboard.
    /// </summary>
    /// <param name="newLevel">latest level reached by the player</param>
    public void SaveDogLevel(int newLevel)
    {
        // Write the new global level if Firebase and a signed-in user are ready
        if (ready && db != null && auth != null && auth.CurrentUser != null)
        {
            db.Child("dogs/" + dogDbKey + "/globalLevel").SetValueAsync(newLevel);
        }
    }

    /// <summary>
    /// Saves a graduation pledge message to Firebase.
    /// </summary>
    /// <param name="pledgeMessage">message entered by the player on graduation</param>
    public void SavePledge(string pledgeMessage)
    {
        // Make sure Firebase and a signed-in user are ready before writing
        if (ready && db != null && auth != null && auth.CurrentUser != null)
        {
            // Fall back to a default cheering message if the input box was left empty
            string cleanMsg = "Cheering for Hufflepuff to find a forever home!";
            if (!string.IsNullOrWhiteSpace(pledgeMessage))
            {
                cleanMsg = pledgeMessage.Trim();
            }

            // Generate a new unique key under pledges
            string key = db.Child("pledges").Push().Key;

            // Use the account email or fall back to a guest label
            string userEmail = "Guest Adopter";
            if (!string.IsNullOrEmpty(auth.CurrentUser.Email))
            {
                userEmail = auth.CurrentUser.Email;
            }

            // Write all fields together so the Firebase validation rule passes on the first try
            Dictionary<string, object> pledgeData = new Dictionary<string, object>();
            pledgeData["user"] = userEmail;
            pledgeData["message"] = cleanMsg;
            pledgeData["timestamp"] = ServerValue.Timestamp;

            db.Child("pledges").Child(key).SetValueAsync(pledgeData);
        }
    }
}