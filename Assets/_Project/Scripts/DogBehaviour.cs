/*
 * Hufflepuff
 * Darryl Yap & Raenyssa Lim Wan Rui
 * DDA x ITD ASG1
 *
 * DogBehaviour.cs
 */

using UnityEngine;

/// <summary>
/// Component links on the dog prefab plus trigger detection for toy cards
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

    private void OnTriggerEnter(Collider other)
    {
        // Unity calls this when another trigger collider overlaps the dog, only toy and treat cards trigger playtime
        if (!other.CompareTag("Toy") && !other.CompareTag("Treat"))
        {
            return;
        }

        // hand off to ARPetManager with the card's world position
        if (ARPetManager.Instance != null)
        {
            ARPetManager.Instance.OnToyCardTouchedDog(other.transform.position);
        }
    }
}