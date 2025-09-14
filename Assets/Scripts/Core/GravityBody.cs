// GravityBody.cs
using System.Collections;
using UnityEngine;

public class GravityBody : MonoBehaviour
{
    [Header("Gravedad")]
    [SerializeField] private float gravity = -25f;
    [SerializeField] private float terminalFallSpeed = -40f;

    [Header("Aterrizaje")]
    [SerializeField] private float landSnapTolerance = 0.06f;
    [SerializeField] private float groundClearance = 0.02f;

    [Header("Detección de suelo")]
    [SerializeField] private float groundCheckDistance = 2f;
    [SerializeField] private float probeRadius = 0.2f;
    [SerializeField] private LayerMask groundMask;

    private Coroutine fallRoutine;

    public bool IsFalling => fallRoutine != null;

    private void OnValidate()
    {
        if (groundMask.value == 0)
            groundMask = LayerMask.GetMask("Solid", "solid");
        groundCheckDistance = Mathf.Max(0.01f, groundCheckDistance);
        landSnapTolerance = Mathf.Max(0.0f, landSnapTolerance);
        groundClearance = Mathf.Clamp(groundClearance, 0.001f, 0.1f);
    }

    public void StartFalling()
    {
        if (fallRoutine == null)
            fallRoutine = StartCoroutine(FallUntilGround());
    }

    public bool HasGroundAt(int gridX, int gridZ)
    {
        float originY = transform.position.y + 0.5f;
        Vector3 origin = new Vector3(gridX, originY, gridZ);

        if (probeRadius > 0f)
            return Physics.SphereCast(
                origin, probeRadius, Vector3.down, out _,
                groundCheckDistance, groundMask, QueryTriggerInteraction.Ignore);
        else
            return Physics.Raycast(
                origin, Vector3.down, groundCheckDistance,
                groundMask, QueryTriggerInteraction.Ignore);
    }

    private bool GroundHitBelow(out RaycastHit hit)
    {
        Vector3 origin = transform.position + Vector3.up * 0.1f;

        if (probeRadius > 0f)
            return Physics.SphereCast(
                origin, probeRadius, Vector3.down, out hit,
                groundCheckDistance, groundMask, QueryTriggerInteraction.Ignore);
        else
            return Physics.Raycast(
                origin, Vector3.down, out hit,
                groundCheckDistance, groundMask, QueryTriggerInteraction.Ignore);
    }

    private float BaseToCenterWorld()
    {
        float baseToCenter = 0.9f; // valor por defecto si no hay cápsula
        var cap = GetComponent<CapsuleCollider>();
        if (cap)
        {
            Vector3 lossy = transform.lossyScale;
            float scaleY = Mathf.Abs(lossy.y);
            float scaleXZ = Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.z));
            float r = Mathf.Max(0f, cap.radius * scaleXZ - 0.01f);
            float halfWorld = Mathf.Max(0f, (cap.height * scaleY) * 0.5f - r);
            baseToCenter = halfWorld;
        }
        return baseToCenter;
    }

    private IEnumerator FallUntilGround()
    {
        float vSpeed = 0f;
        float baseToCenter = BaseToCenterWorld();

        const float longProbe = 200f;

        while (true)
        {
            // Ray largo hacia abajo: más robusto con malla de nivel
            Vector3 rayOrigin = transform.position + Vector3.up * 0.5f;
            if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, longProbe, groundMask, QueryTriggerInteraction.Ignore))
            {
                float targetY = hit.point.y + baseToCenter + groundClearance;

                // Si estamos muy cerca (o ya por debajo) y bajando, snapea y termina
                if (transform.position.y <= targetY + landSnapTolerance && vSpeed <= 0f)
                {
                    float snapX = Mathf.Round(transform.position.x);
                    float snapZ = Mathf.Round(transform.position.z);
                    transform.position = new Vector3(snapX, targetY, snapZ);
                    break;
                }
            }

            // seguir cayendo
            vSpeed = Mathf.Max(terminalFallSpeed, vSpeed + gravity * Time.deltaTime);
            transform.position += new Vector3(0f, vSpeed * Time.deltaTime, 0f);
            yield return null;
        }

        fallRoutine = null;
    }
}
