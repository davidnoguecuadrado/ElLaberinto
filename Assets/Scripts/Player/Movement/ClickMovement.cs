using UnityEngine;
using System.Collections;
using System.Collections.Generic;

[RequireComponent(typeof(LineRenderer))]
public class ClickMovement : MonoBehaviour
{
    [Header("Input / Click")]
    [SerializeField] private Camera cam;                 // si es null, usa Camera.main
    [SerializeField] private LayerMask clickMask;        // capas clicables (añade Solid/solid)

    [Header("Capas / Grid")]
    [SerializeField] private LayerMask obstacleMask;     // Solid/solid (pared/suelo)
    [SerializeField] private float cellSize = 1f;

    [Header("Movimiento")]
    [SerializeField] private float moveSpeed = 6f;
    [SerializeField] private float maxStepHeight = 1f;   // subir 1 bloque
    [SerializeField] private float maxDropDistance = 3f; // bajar hasta 3 bloques
    [SerializeField] private float skin = 0.02f;         // margen anti-pegado

    [Header("Preview")]
    [SerializeField] private bool previewOnHover = true;
    [SerializeField] private float previewYOffset = 0.05f;
    [SerializeField] private Color reachableColor = new Color(0f, 1f, 1f, 0.9f); // cian
    [SerializeField] private Color blockedColor = new Color(1f, 0.2f, 0.2f, 0.9f); // rojo
    [SerializeField] private float lineWidth = 0.05f;

    [Header("Estado / Gestión (opcional)")]
    [SerializeField] private PlayerMovementManager playerMovementManager;

    private GravityBody gravityBody;
    private CapsuleCollider cap;
    private Coroutine pathRoutine;
    private LineRenderer lr;

    // cache de último preview
    private List<Vector3> lastPreviewPath = new List<Vector3>();
    private bool lastPreviewReachesTarget = false;

    void OnValidate()
    {
        if (obstacleMask.value == 0)
            obstacleMask = LayerMask.GetMask("Solid", "solid");
        if (clickMask.value == 0)
            clickMask = LayerMask.GetMask("Solid", "solid");
    }

    void Awake()
    {
        if (!cam) cam = Camera.main;
        if (playerMovementManager == null)
            playerMovementManager = GetComponent<PlayerMovementManager>();

        gravityBody = GetComponent<GravityBody>();
        cap = GetComponent<CapsuleCollider>();
        lr = GetComponent<LineRenderer>();

        if (!cap) Debug.LogError("[ClickMovement] Añade un CapsuleCollider al Player.");

        // Config LineRenderer
        lr.positionCount = 0;
        lr.useWorldSpace = true;
        lr.widthMultiplier = lineWidth;
        if (lr.material == null)
        {
            var mat = new Material(Shader.Find("Sprites/Default"));
            lr.material = mat;
        }
        lr.startColor = lr.endColor = reachableColor; // color por defecto
        lr.textureMode = LineTextureMode.Stretch;
        lr.enabled = false; // <-- oculto por defecto
    }

    void OnDisable()
    {
        ClearPreview(); // asegúrate de que se oculta al desactivar el componente
    }

    void Update()
    {
        if (cap == null || gravityBody == null) { ClearPreview(); return; }

        // BLOQUEA el click si estás en modo free (y oculta preview)
        if (playerMovementManager != null && playerMovementManager.freemove) { ClearPreview(); return; }

        if (gravityBody.IsFalling) { ClearPreview(); return; }

        // 1) Vista previa al pasar el ratón
        Vector2Int startXZ = new Vector2Int(Mathf.RoundToInt(transform.position.x), Mathf.RoundToInt(transform.position.z));
        float startY = transform.position.y;

        Vector2Int hoverXZ;
        bool hasHover = TryGetClickCell(out hoverXZ);

        if (previewOnHover && hasHover)
        {
            PlanPathPreview(startXZ, startY, hoverXZ, out lastPreviewPath, out lastPreviewReachesTarget);
            DrawPreview(lastPreviewPath, lastPreviewReachesTarget);
        }
        else
        {
            ClearPreview();
        }

        // 2) Click izquierdo → seguir la ruta planificada
        if (Input.GetMouseButtonDown(0) && hasHover)
        {
            if (pathRoutine != null) { StopCoroutine(pathRoutine); pathRoutine = null; }

            // Recalcular para robustez antes de moverse
            List<Vector3> plannedWorld;
            bool reaches;
            PlanPathPreview(startXZ, startY, hoverXZ, out plannedWorld, out reaches);

            if (plannedWorld.Count > 0 && reaches)
            {
                ClearPreview(); // ocultar durante el movimiento
                pathRoutine = StartCoroutine(FollowPlanned(plannedWorld));
            }
            // Si no alcanzable, no hacemos nada (la preview ya se ve roja)
        }
    }

    // -------------------- Click & Preview --------------------

    private bool TryGetClickCell(out Vector2Int cellXZ)
    {
        cellXZ = default;
        if (!cam) return false;

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out RaycastHit hit, 2000f, clickMask, QueryTriggerInteraction.Ignore))
        {
            Vector3 p = hit.point;
            // Si clicas la cara lateral de un bloque, desplazamos media celda hacia fuera
            if (hit.normal.y < 0.5f)
                p += new Vector3(hit.normal.x, 0f, hit.normal.z) * (cellSize * 0.5f);

            cellXZ = new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));
            return true;
        }
        return false;
    }

    private void PlanPathPreview(Vector2Int startXZ, float startY, Vector2Int targetXZ, out List<Vector3> worldPath, out bool reachesTarget)
    {
        worldPath = new List<Vector3>();
        reachesTarget = false;

        List<Vector2Int> gridPath = BuildCardinalPath(startXZ, targetXZ, 4096);
        if (gridPath.Count == 0) return;

        Vector2Int curXZ = startXZ;
        float curY = startY;

        foreach (var stepXZ in gridPath)
        {
            Vector3 planned;

            // 1) Mismo nivel / bajada controlada
            if (TryPlanMove(curXZ, stepXZ, curY, 0f, maxDropDistance, out planned))
            {
                worldPath.Add(new Vector3(planned.x, planned.y + previewYOffset, planned.z));
                curXZ = stepXZ;
                curY = planned.y;
                continue;
            }

            // 2) Escalón +1
            if (TryPlanMove(curXZ, stepXZ, curY + maxStepHeight, 0.25f, 1.25f, out planned))
            {
                worldPath.Add(new Vector3(planned.x, planned.y + previewYOffset, planned.z));
                curXZ = stepXZ;
                curY = planned.y;
                continue;
            }

            // bloqueado → cortamos
            reachesTarget = false;
            return;
        }

        // Si hemos recorrido todo el gridPath, llegamos
        reachesTarget = true;
    }

    private void DrawPreview(List<Vector3> path, bool ok)
    {
        if (path == null || path.Count == 0)
        {
            ClearPreview();
            return;
        }

        lr.enabled = true; // <-- mostrar línea cuando hay preview
        lr.startColor = lr.endColor = ok ? reachableColor : blockedColor;

        // Añadimos el punto inicial (posición actual) al principio
        lr.positionCount = path.Count + 1;
        lr.SetPosition(0, new Vector3(transform.position.x, transform.position.y + previewYOffset, transform.position.z));
        for (int i = 0; i < path.Count; i++)
            lr.SetPosition(i + 1, path[i]);
    }

    private void ClearPreview()
    {
        // ocultar completamente el LineRenderer cuando no se usa
        lr.positionCount = 0;
        lr.enabled = false; // <-- esconder
    }

    // Ruta cardinal simple (prioriza el eje con mayor delta)
    private List<Vector2Int> BuildCardinalPath(Vector2Int start, Vector2Int end, int maxSteps)
    {
        List<Vector2Int> path = new List<Vector2Int>();
        Vector2Int cur = start;
        int steps = 0;

        while (cur != end && steps++ < maxSteps)
        {
            Vector2Int delta = end - cur;
            Vector2Int step = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)
                ? new Vector2Int(Mathf.Clamp(delta.x, -1, 1), 0)
                : new Vector2Int(0, Mathf.Clamp(delta.y, -1, 1));

            cur += step;
            path.Add(cur);
        }

        return path;
    }

    // -------------------- Núcleo volumétrico (mismo que FreePlayerActions) --------------------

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
        Vector3 delta = toCenter - fromCenter; delta.y = 0f;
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

    private bool TryPlanMove(Vector2Int curXZ, Vector2Int destXZ, float approxY, float searchUp, float searchDown, out Vector3 planned)
    {
        planned = default;

        Vector3 fromCenter = new Vector3(curXZ.x, approxY, curXZ.y);
        Vector3 toCenter = new Vector3(destXZ.x, approxY, destXZ.y);

        if (!HorizontalPathClear(fromCenter, toCenter))
            return false;

        if (!CanOccupy(toCenter))
            return false;

        if (!TryFindGroundY(destXZ, approxY, searchUp, searchDown, out float ySnap))
            return false;

        Vector3 occupyCenter = new Vector3(destXZ.x, ySnap, destXZ.y);
        if (!CanOccupy(occupyCenter))
            return false;

        planned = occupyCenter;
        return true;
    }

    // -------------------- Seguir la ruta planificada --------------------

    private IEnumerator FollowPlanned(List<Vector3> worldPath)
    {
        ClearPreview(); // ocultar preview durante el movimiento

        foreach (var dest in worldPath)
        {
            yield return MovePathTo(dest);
            if (gravityBody.IsFalling) break; // seguridad
        }

        pathRoutine = null;
    }

    // Movimiento de un paso (bajar: XZ luego Y; subir: Y luego XZ)
    private IEnumerator MovePathTo(Vector3 destination)
    {
        float y0 = transform.position.y;
        float y1 = destination.y;

        // BAJAR: primero XZ, luego Y
        if (y1 < y0 - 0.001f)
        {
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

            while (Mathf.Abs(transform.position.y - y1) > 0.001f)
            {
                float nextY = Mathf.MoveTowards(transform.position.y, y1, moveSpeed * Time.deltaTime);
                transform.position = new Vector3(transform.position.x, nextY, transform.position.z);
                yield return null;
            }
        }
        // SUBIR: primero Y, luego XZ
        else if (y1 > y0 + 0.001f)
        {
            while (Mathf.Abs(transform.position.y - y1) > 0.001f)
            {
                float nextY = Mathf.MoveTowards(transform.position.y, y1, moveSpeed * Time.deltaTime);
                transform.position = new Vector3(transform.position.x, nextY, transform.position.z);
                yield return null;
            }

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
        // MISMO NIVEL: solo XZ
        else
        {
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

        // Snap final exacto a ese paso
        transform.position = new Vector3(destination.x, destination.y, destination.z);

        // Seguridad post-movimiento: ajustar a suelo si existe, si no caer
        Vector2Int curXZ = new Vector2Int(Mathf.RoundToInt(transform.position.x), Mathf.RoundToInt(transform.position.z));
        if (!TryFindGroundY(curXZ, transform.position.y, 0.25f, maxDropDistance, out float ySnapNow))
            gravityBody.StartFalling();
        else
            transform.position = new Vector3(transform.position.x, ySnapNow, transform.position.z);
    }
}
