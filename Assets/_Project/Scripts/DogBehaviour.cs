using UnityEngine;

public class DogBehaviour : MonoBehaviour
{
    [Header("Dog Parts")]
    public Animator animator;
    public ParticleSystem heartParticles;
    public ParticleSystem bubbleParticles;
    public AudioSource audioSource;
    public AudioClip barkSound;
    public AudioClip levelUpSound;

    // Runs when the physical Toy Card touches Hufflepuff
    private void OnTriggerEnter(Collider other)
    {
        if ((other.CompareTag("Toy") || other.CompareTag("Treat")) && ARPetManager.Instance != null)
        {
            ARPetManager.Instance.OnToyCardTouchedDog(other.transform.position);
        }
    }
}