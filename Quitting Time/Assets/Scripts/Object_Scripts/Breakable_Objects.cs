using UnityEngine;

public class Breakable_Objects : MonoBehaviour
{
    public GameObject BrokenObject;
    public AudioSource BrokenSound;
    public AudioClip breakingSound;

    // Update is called once per frame
    private void OnCollisionEnter(Collision collision)
    {

        if(collision.gameObject.CompareTag("Floor"))
        {
            Instantiate(BrokenObject, transform.position, transform.rotation);
            Destroy(gameObject);
            BrokenSound.PlayOneShot(breakingSound);
        }

    }
}
