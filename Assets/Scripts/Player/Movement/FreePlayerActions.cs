using UnityEngine;
using System.Collections;

public class FreePlayerActions : MonoBehaviour
{
    [Header("Capas / Grid")]
    [SerializeField] private LayerMask obstacleMask; // Incluye Solid/solid
    [SerializeField] private float cellSize = 1f;

    [Header("Movimiento")]
    [SerializeField] private float moveSpeed = 6f;
    [SerializeField] private float maxStepHeight = 1f;   // subir 1 bloque
    [SerializeField] private float maxDropDistance = 3f; // bajar hasta 3 bloques
    [SerializeField] private float skin = 0.02f;         // margen anti-pegado

    [Header("Estado / Gestión")]
    [SerializeField] private PlayerMovementManager playerMovementManager;

    private Coroutine moveRoutine;
    private GravityBody gravityBody;
    private CapsuleCollider cap;

    void OnValidate()
    {
        if (obstacleMask.value == 0)
            obstacleMask = LayerMask.GetMask("Solid", "solid");
    }

    void Awake()
    {
        if (playerMovementManager == null)
            playerMovementManager = GetComponent<PlayerMovementManager>();

        gravityBody = GetComponent<GravityBody>();
        cap = GetComponent<CapsuleCollider>();

        if (!cap)
            Debug.LogError("[FreePlayerActions] Añade un CapsuleCollider al Player.");
    }

    void Update()
    {
        if (playerMovementManager == null || gravityBody == null || cap == null) return;
        if (!playerMovementManager.freemove || gravityBody.IsFalling) return;
        if (moveRoutine != null) return;

        Vector2Int dir = ReadInputDirection();
        if (dir == Vector2Int.zero) return;

        Vector2Int curXZ = new Vector2Int(
            Mathf.RoundToInt(transform.position.x),
            Mathf.RoundToInt(transform.position.z)
        );

        Vector2Int destXZ = curXZ + dir;
        float curY = transform.position.y;

        if (TryPlanMove(curXZ, destXZ, curY, 0f, maxDropDistance, out Vector3 planned))
        {
            moveRoutine = StartCoroutine(MovePathTo(planned));
            return;
        }

        if (TryPlanMove(curXZ, destXZ, curY + maxStepHeight, 0.25f, 1.25f, out planned))
        {
            moveRoutine = StartCoroutine(MovePathTo(planned));
            return;
        }

        if (TryFindGroundY(curXZ, curY, 0.25f, maxDropDistance, out float ySnap))
        {
            if (Mathf.Abs(transform.position.y - ySnap) > 0.001f)
                transform.position = new Vector3(transform.position.x, ySnap, transform.position.z);

            return;
        }

        gravityBody.StartFalling();
    }

    private Vector2Int ReadInputDirection()
    {
        int x = 0, z = 0;

        if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) x = -1;
        if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) x = 1;
        if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) z = 1;
        if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) z = -1;

        return new Vector2Int(x, z);
    }

    private void CapsuleAt(Vector3 center, out Vector3 bottom, out Vector3 top, out float radius)
    {
        radius = Mathf.Max(0f, cap.radius - skin);
        float half = Mathf.Max(cap.height * 0.5f - cap.radius, 0f);

        Vector3 up = transform.up;
        Vector3 c = center + cap.center;

        bottom = c - up * half;
        top = c + up * half;
    }

    private bool CanOccupy(Vector3 center)
    {
        CapsuleAt(center, out var b, out var t, out var r);
        return !Physics.CheckCapsule(b, t, r, obstacleMask, QueryTriggerInteraction.Ignore);
    }

    private bool HorizontalPathClear(Vector3 fromCenter, Vector3 toCenter)
    {
        Vector3 delta = toCenter - fromCenter;
        delta.y = 0f;

        float dist = delta.magnitude;
        if (dist <= 1e-5f) return true;

        Vector3 dir = delta / dist;

        CapsuleAt(fromCenter, out var b, out var t, out var r);
        return !Physics.CapsuleCast(b, t, r, dir, dist, obstacleMask, QueryTriggerInteraction.Ignore);
    }

    private bool TryFindGroundY(Vector2Int xz, float approxY, float searchUp, float searchDown, out float ySnap)
    {
        float startY = approxY + searchUp;
        Vector3 startCenter = new Vector3(xz.x, startY, xz.y);

        CapsuleAt(startCenter, out var b, out var t, out var r);

        float dist = searchUp + searchDown + cap.height + 0.1f;

        if (Physics.CapsuleCast(b, t, r, Vector3.down, out RaycastHit hit, dist, obstacleMask, QueryTriggerInteraction.Ignore))
        {
            float baseToCenter = (cap.bounds.center.y - cap.bounds.min.y);
            ySnap = hit.point.y + baseToCenter;
            return true;
        }

        ySnap = approxY;
        return false;
    }

    private bool TryPlanMove(
        Vector2Int curXZ,
        Vector2Int destXZ,
        float approxY,
        float searchUp,
        float searchDown,
        out Vector3 planned
    )
    {
        planned = default;

        Vector3 fromCenter = new Vector3(curXZ.x, approxY, curXZ.y);
        Vector3 toCenter = new Vector3(destXZ.x, approxY, destXZ.y);

        if (!HorizontalPathClear(fromCenter, toCenter)) return false;
        if (!CanOccupy(toCenter)) return false;
        if (!TryFindGroundY(destXZ, approxY, searchUp, searchDown, out float ySnap)) return false;

        Vector3 occupyCenter = new Vector3(destXZ.x, ySnap, destXZ.y);
        if (!CanOccupy(occupyCenter)) return false;

        planned = occupyCenter;
        return true;
    }

    private IEnumerator MovePathTo(Vector3 destination)
    {
        float y0 = transform.position.y;
        float y1 = destination.y;

        if (y1 < y0 - 0.001f)
        {
            // Mover en XZ primero
            Vector3 xzTarget = new Vector3(destination.x, y0, destination.z);

            while ((new Vector3(transform.position.x, 0f, transform.position.z) -
                    new Vector3(xzTarget.x, 0f, xzTarget.z)).sqrMagnitude > 0.0001f)
            {
                Vector3 flatCurrent = new Vector3(transform.position.x, 0f, transform.position.z);
                Vector3 flatDest = new Vector3(xzTarget.x, 0f, xzTarget.z);
                Vector3 toDest = flatDest - flatCurrent;

                float stepLen = Mathf.Min(moveSpeed * Time.deltaTime, toDest.magnitude);
                transform.position += toDest.normalized * stepLen;

                yield return null;
            }

            // Luego bajar en Y
            while (Mathf.Abs(transform.position.y - y1) > 0.001f)
            {
                float nextY = Mathf.MoveTowards(transform.position.y, y1, moveSpeed * Time.deltaTime);
                transform.position = new Vector3(transform.position.x, nextY, transform.position.z);
                yield return null;
            }
        }
        else if (y1 > y0 + 0.001f)
        {
            // Subir en Y primero
            while (Mathf.Abs(transform.position.y - y1) > 0.001f)
            {
                float nextY = Mathf.MoveTowards(transform.position.y, y1, moveSpeed * Time.deltaTime);
                transform.position = new Vector3(transform.position.x, nextY, transform.position.z);
                yield return null;
            }

            // Luego mover en XZ
            Vector3 xzTarget = new Vector3(destination.x, y1, destination.z);

            while ((new Vector3(transform.position.x, 0f, transform.position.z) -
                    new Vector3(xzTarget.x, 0f, xzTarget.z)).sqrMagnitude > 0.0001f)
            {
                Vector3 flatCurrent = new Vector3(transform.position.x, 0f, transform.position.z);
                Vector3 flatDest = new Vector3(xzTarget.x, 0f, xzTarget.z);
                Vector3 toDest = flatDest - flatCurrent;

                float stepLen = Mathf.Min(moveSpeed * Time.deltaTime, toDest.magnitude);
                transform.position += toDest.normalized * stepLen;

                yield return null;
            }
        }
        else
        {
            // Misma Y: mover solo en XZ
            Vector3 xzTarget = new Vector3(destination.x, y0, destination.z);

            while ((new Vector3(transform.position.x, 0f, transform.position.z) -
                    new Vector3(xzTarget.x, 0f, xzTarget.z)).sqrMagnitude > 0.0001f)
            {
                Vector3 flatCurrent = new Vector3(transform.position.x, 0f, transform.position.z);
                Vector3 flatDest = new Vector3(xzTarget.x, 0f, xzTarget.z);
                Vector3 toDest = flatDest - flatCurrent;

                float stepLen = Mathf.Min(moveSpeed * Time.deltaTime, toDest.magnitude);
                transform.position += toDest.normalized * stepLen;

                yield return null;
            }
        }

        transform.position = new Vector3(destination.x, y1, destination.z);
        moveRoutine = null;

        Vector2Int curXZ = new Vector2Int(
            Mathf.RoundToInt(transform.position.x),
            Mathf.RoundToInt(transform.position.z)
        );

        if (!TryFindGroundY(curXZ, transform.position.y, 0.25f, maxDropDistance, out float ySnapNow))
            gravityBody.StartFalling();
        else
            transform.position = new Vector3(transform.position.x, ySnapNow, transform.position.z);
    }
}
