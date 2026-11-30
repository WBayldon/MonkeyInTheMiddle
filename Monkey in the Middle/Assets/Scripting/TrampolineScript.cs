using StarterAssets;
using UnityEngine;
using Invector.vCharacterController;

[RequireComponent(typeof(Rigidbody))]
public class TrampolineScript : MonoBehaviour
{
    public float trampolineSpeed;
    public bool bounceByVelocity;

    /// <summary>
    /// Handles bounce collisions
    /// </summary>
    /// <param name="other"></param>
    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") || other.gameObject.layer == 6)
        {
            if (other.TryGetComponent(out Rigidbody rb))
            {
                Vector3 normal = transform.up;
                float downSpeed = Mathf.Abs(rb.linearVelocity.y);

                if (bounceByVelocity)
                    rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z) + normal * downSpeed;
                else
                    rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z) + normal * trampolineSpeed;

                // if you don't exit the bounce collider or ground or something within some number of vThirdPersonMotor.MoveCharacter calls
                // it stops the trampoline velocity for some reason. I got around this by disabling the part that was overriding the velocity
                // after bouncing on a trampoline. 3 calls seems to consistently solve the issue.
                if (other.CompareTag("Player"))
                    vThirdPersonMotor.trampolineBounce = 3;
            }
        }
    }
}
