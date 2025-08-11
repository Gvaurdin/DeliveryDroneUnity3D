using UnityEngine;

public class Drone : MonoBehaviour
{
    [Header("Motion")]
    [SerializeField] private float _speed = 3f;
    [SerializeField] private Transform _base;
    [SerializeField] private Transform[] _wayPoints;

    [Header("Cargo")]
    [SerializeField] private Transform cargoPlace;
    [SerializeField] private float dropRadius = 0.6f;

    [Header("Grounding")]
    [SerializeField] private LayerMask groundMask;        // почему: только земля для raycast
    [SerializeField] private float groundOffset = 0.05f;  // почему: избежать мерцания в плоскости
    [SerializeField] private float groundProbeUp = 2.0f;  // почему: старт луча над дроном
    [SerializeField] private float groundProbeDown = 5.0f;

    private int currentWayPont = 0;
    private bool _isHaveCommand = false;
    private bool _isHaveResource = false;
    private Transform _target;
    private Resource tempResource;
    private Counter homeCounter;
    private BuildSite homeBuild;
    private CommandCenter _cc;

    private void Awake()
    {
        _cc = FindObjectOfType<CommandCenter>();
    }

    private void Update()
    {
        bool moved = false;

        if (_isHaveCommand && _target != null)
        {
            MoveTo(_target);
            moved = true;
        }
        else if (_isHaveResource)
        {
            var dropTarget = GetDropTarget();
            if (dropTarget != null)
            {
                if ((transform.position - dropTarget.position).sqrMagnitude <= dropRadius * dropRadius)
                {
                    DropAtHome();
                }
                else
                {
                    MoveTo(dropTarget);
                    moved = true;
                }
            }
            else if (_base != null)
            {
                MoveTo(_base);
                moved = true;
            }
            else
            {
                moved = FreeMove();
            }
        }
        else
        {
            moved = FreeMove();
        }

        if (moved) GroundClamp(); // почему: не позволяем уйти под/над пол
    }

    private bool FreeMove()
    {
        if (_wayPoints == null || _wayPoints.Length == 0) return false;
        if (currentWayPont < 0 || currentWayPont >= _wayPoints.Length)
            currentWayPont = 0;

        MoveTo(_wayPoints[currentWayPont]);

        if (Vector3.SqrMagnitude(transform.position - _wayPoints[currentWayPont].position) < 0.04f)
            currentWayPont = (currentWayPont + 1) % _wayPoints.Length;

        return true;
    }

    private void MoveTo(Transform target)
    {
        if (target == null) return;
        transform.position = Vector3.MoveTowards(transform.position, target.position, _speed * Time.deltaTime);
        var look = target.position; look.y = transform.position.y;
        transform.LookAt(look);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.TryGetComponent(out Point _))
        {
            if (_wayPoints != null && _wayPoints.Length > 0)
                currentWayPont = (currentWayPont + 1) % _wayPoints.Length;
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (_isHaveResource && collision.gameObject.TryGetComponent(out BuildSite buildSite))
        {
            DropAt(buildSite, null);
            return;
        }

        if (_isHaveResource && collision.gameObject.TryGetComponent(out Counter baseCounter))
        {
            DropAt(null, baseCounter);
            return;
        }

        if (collision.gameObject.TryGetComponent(out Resource resource))
        {
            if (_target != null && resource.transform == _target)
            {
                LoadCargo(resource);
            }
        }
    }

    // ---------- Сдача ----------
    private void DropAtHome()
    {
        if (homeBuild != null) { DropAt(homeBuild, null); return; }
        if (homeCounter != null) { DropAt(null, homeCounter); return; }
        UnloadCargo();
        _cc?.AddDrone(this);
    }

    private void DropAt(BuildSite build, Counter counter)
    {
        UnloadCargo();
        if (build != null) build.ReceiveResource();
        if (counter != null) counter.CounterAdd();

        // безопасный отскок по горизонтали + приземление
        var from = build != null ? build.transform : counter != null ? counter.transform : _base;
        SafeEjectFrom(from, 1.0f);
        GroundClamp();

        _cc?.AddDrone(this);
    }

    private void SafeEjectFrom(Transform from, float distance)
    {
        if (from == null) return;

        Vector3 dir = (transform.position - from.position);
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;

        Vector3 target = from.position + dir.normalized * distance;
        transform.position = target;
    }

    // ---------- Прилеп к земле ----------
    private void GroundClamp()
    {
        // луч вниз от точки над дроном
        Vector3 probeStart = transform.position + Vector3.up * groundProbeUp;
        float maxDist = groundProbeUp + groundProbeDown;

        if (Physics.Raycast(probeStart, Vector3.down, out var hit, maxDist, groundMask, QueryTriggerInteraction.Ignore))
        {
            Vector3 p = hit.point + Vector3.up * groundOffset;
            transform.position = new Vector3(transform.position.x, p.y, transform.position.z);
        }
        // иначе не трогаем Y — значит, не попали в землю (mask/коллайдер)
    }

    // ---------- Груз ----------
    private void UnloadCargo()
    {
        tempResource = null;
        foreach (Transform child in cargoPlace)
        {
            if (child.gameObject.TryGetComponent(out Resource res))
            { tempResource = res; break; }
        }

        if (tempResource != null)
        {
            if (tempResource.TryGetComponent<Rigidbody>(out var rb))
            {
                rb.isKinematic = false;
                rb.detectCollisions = true;
            }
            tempResource.transform.SetParent(null, true);
            Destroy(tempResource.gameObject);
            tempResource = null;
        }

        _isHaveResource = false;
        _target = null;
        _isHaveCommand = false;
    }

    private void LoadCargo(Resource resource)
    {
        resource.transform.SetParent(cargoPlace, worldPositionStays: false);
        resource.transform.localPosition = Vector3.zero;
        resource.transform.localRotation = Quaternion.identity;

        if (resource.TryGetComponent<Rigidbody>(out var rb))
        {
            rb.isKinematic = true;
            rb.detectCollisions = false;
        }

        _isHaveResource = true;
        _isHaveCommand = false;
    }

    // ---------- Публичное API ----------
    public void takeCommand(Transform resource)
    {
        _target = resource;
        _isHaveCommand = true;
    }

    public void Initialize(Transform baseTransform, Transform[] wayPoints)
    {
        _base = baseTransform;
        _wayPoints = wayPoints ?? System.Array.Empty<Transform>();
        currentWayPont = 0;
        GroundClamp(); // почему: сразу выровнять высоту при инициализации
    }

    public void SetBase(Transform newBase) => _base = newBase;
    public Transform GetHome() => _base;

    public void SetHome(Counter counter) { homeCounter = counter; homeBuild = null; }
    public void SetHome(BuildSite build) { homeBuild = build; homeCounter = null; }

    public Transform GetDropTarget()
    {
        if (homeBuild != null) return homeBuild.transform;
        if (homeCounter != null) return homeCounter.transform;
        return _base;
    }
}