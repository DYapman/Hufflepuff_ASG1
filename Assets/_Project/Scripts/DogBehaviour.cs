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
        // Unity calls this when another trigger collider overlaps the dog, used here to detect toy cards
        if (!other.CompareTag("Toy") && !other.CompareTag("Treat"))
        {
            return;
        }

        if (ARPetManager.Instance != null)
        {
            // hand off the card's world position so ARPetManager can run playtime
            ARPetManager.Instance.OnToyCardTouchedDog(other.transform.position);
        }
    }
}