using UnityEngine;

/// <summary>
/// Holds references to Hufflepuff's components and detects toy card collisions.
/// </summary>
public class DogBehaviour : MonoBehaviour
{
    [Header("Dog Parts")]
    public Animator animator;
    public ParticleSystem heartParticles;
    public ParticleSystem bubbleParticles;
    public AudioSource audioSource;
    public AudioClip barkSound;
    public AudioClip levelUpSound;

    /// <summary>
    /// Runs when another trigger collider touches Hufflepuff.
    /// </summary>
    
    private void OnTriggerEnter(Collider other)
    {
        // Check if the object touching Hufflepuff is the toy or treat card
        if (other.CompareTag("Toy") || other.CompareTag("Treat"))
        {
            // Tell the pet script so Hufflepuff plays with the toy
            if (ARPetManager.Instance != null)
            {
                ARPetManager.Instance.OnToyCardTouchedDog(other.transform.position);
            }
        }
    }
}