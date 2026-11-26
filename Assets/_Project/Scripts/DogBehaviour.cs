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

    // Runs when the physical Treat Card touches the dog!
    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Treat") && ARPetManager.Instance != null)
        {
            ARPetManager.Instance.OnTreatCardTouchedDog(other.transform.position);
        }
    }
}