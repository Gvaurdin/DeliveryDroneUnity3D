using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class CommandCenter : MonoBehaviour
{
    [Header("Base (текущая активная на сцене)")]
    [SerializeField] private Scaner scaner;
    [SerializeField] private Drone[] drones;          // стартовые дроны (на сцене) — можно оставить пустым
    [SerializeField] private Counter counter;         // Counter базовой (старой) базы на сцене
    [SerializeField] private Drone dronePrefab;
    [SerializeField] private Transform spawnPoint;    // SpawnDrones базовой базы
    [SerializeField] private Transform baseTransform; // корень базовой базы (коллайдер с Counter!)
    [SerializeField] private Transform[] _wayPoints;  // вейпоинты базовой базы
    [SerializeField] private Text gameOverText;
    [SerializeField] private Text countersText;

    [Header("Build")]
    [SerializeField] private GameObject newBasePrefab; // префаб стройки (NewBase)
    [SerializeField] private GameObject basePrefab;    // префаб полноценной базы
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private string mainLabel = "Main";
    [SerializeField] private string buildLabel = "Build";
    [SerializeField] private string newLabel = "New";

    private const KeyCode scanKey = KeyCode.UpArrow;

    // ----- внутренняя модель одной базы -----
    private class BaseData
    {
        public string Name;
        public Transform Root;
        public Transform Spawn;
        public Transform[] Waypoints;
        public Counter Counter;
        public Scaner Scanner;
        public int CurrentDrones;

        public Drone ParentDrone;
        public readonly List<Drone> HelperDrones = new();

        // антидубль
        public bool SpawnInProgress = false;
        public float LastSpawnTime = -999f;
    }

    // Основная (старая) база и возможная новая
    private BaseData mainBase;       // старая/первая база — всегда существует
    private BaseData newBase;        // появляется после стройки (может быть null)

    private readonly Dictionary<Counter, BaseData> counter2Base = new();
    private readonly Queue<Drone> queueDrones = new();
    private Queue<Resource> queueResorces = new();

    // Управление стройкой
    private BuildSite activeBuild;
    private GameObject activeNewBaseGO;
    private readonly List<Drone> buildHelpers = new(); // 2 дрона, работающие на стройке
    private bool droneJustCreated = false; // подавление мгновенной выдачи задачи только что созданному дрону

    // HUD: сверху — стройка, ниже — старая база, нижняя — новая база (если есть)
    private bool buildActive;
    private int buildCurr, buildReq;
    private static string F(string label, int cur, int max) => $"{label}: {cur}/{max}";

    // -------------- lifecycle --------------
    private void Awake()
    {
        // Сформировать mainBase из сцены
        mainBase = new BaseData
        {
            Name = "Main",
            Root = baseTransform,
            Spawn = spawnPoint,
            Waypoints = _wayPoints,
            Counter = counter,
            Scanner = scaner,
            CurrentDrones = 0
        };
        RegisterBase(mainBase);

        // Если на сцене есть стартовые — считаем их «штатными»
        if (drones != null)
        {
            foreach (var d in drones)
            {
                if (d == null) continue;
                d.Initialize(mainBase.Root, mainBase.Waypoints);
                queueDrones.Enqueue(d);
                mainBase.CurrentDrones++;
            }
        }

        // eсли хотим создавать 3 дрона строго накоплением, просто не кладем сюда стартовых
        // и счётчик MaxReached создаст их через SpawnDroneForBase.

        gameOverText.gameObject.SetActive(false);
        UpdateCountersHud();
    }

    private void Update()
    {
        if (Input.GetMouseButtonDown(0))
            TryPlaceBuildSite();

        if (droneJustCreated)
        {
            droneJustCreated = false;
            return;
        }

        // cканирование — либо вокруг стройки, либо вокруг активной основной базы
        if (Input.GetKeyDown(scanKey))
        {
            var scannerToUse = (activeBuild != null && !activeBuild.IsComplete)
                ? activeBuild.SiteScanner
                : mainBase.Scanner;

            queueResorces = scannerToUse.Scan(queueResorces);
        }

        if (queueDrones.Count > 0 && queueResorces.Count > 0)
        {
            var target = queueResorces.Dequeue()?.transform;
            if (target != null)
            {
                var drone = queueDrones.Dequeue();
                sendDrone(drone, target);
            }
        }
    }

    // -------------- build flow --------------
    private void TryPlaceBuildSite()
    {
        if (activeBuild != null && !activeBuild.IsComplete) return;
        if (mainBase.CurrentDrones < 3) return;

        if (!Physics.Raycast(Camera.main.ScreenPointToRay(Input.mousePosition), out var hit, 1000f, groundMask))
            return;

        activeNewBaseGO = Instantiate(newBasePrefab, hit.point, Quaternion.identity);
        activeBuild = activeNewBaseGO.GetComponent<BuildSite>();
        if (activeBuild == null)
        {
            Debug.LogError("На префабе NewBase нет компонента BuildSite!");
            return;
        }
        activeBuild.Completed += OnBuildCompleted;
        activeBuild.ProgressChanged += OnBuildProgress;

        // HUD стройки
        buildActive = true;
        buildCurr = activeBuild.Count;
        buildReq = activeBuild.Required;
        UpdateCountersHud();

        // ровно 2 помощника на стройку, родитель остаётся на базе
        AssignTwoHelpersToBuild();
    }

    private void OnBuildProgress(int curr, int req)
    {
        buildCurr = curr;
        buildReq = req;
        UpdateCountersHud();
    }

    private void OnBuildCompleted(BuildSite site)
    {
        if (activeBuild != null)
            activeBuild.ProgressChanged -= OnBuildProgress;

        var pos = site.transform.position;
        var rot = site.transform.rotation;

        if (activeNewBaseGO != null) Destroy(activeNewBaseGO);
        activeNewBaseGO = null;
        activeBuild = null;

        var baseGO = Instantiate(basePrefab, pos, rot);
        newBase = BuildBaseDataFromRoot(baseGO.transform, "NewBase");

        if (newBase.Counter != null)
        {
            newBase.Counter.AccumulateToMax = false;
            newBase.Counter.ResetToZero();
        }
        newBase.CurrentDrones = 0;

        // ровно один дрон
        SpawnDroneForBase(newBase);

        // только теперь подписываемся
        RegisterBase(newBase);

        ReturnHelpersToMain();

        buildActive = false;
        UpdateCountersHud();
    }

    // -------------- helpers & roles --------------
    private void AssignTwoHelpersToBuild()
    {
        buildHelpers.Clear();
        EnsureMainRoles();

        foreach (var d in mainBase.HelperDrones)
        {
            if (d == null) continue;
            buildHelpers.Add(d);
            if (buildHelpers.Count >= 2) break;
        }

        while (buildHelpers.Count < 2 && queueDrones.Count > 0)
        {
            var d = queueDrones.Dequeue();
            if (d == mainBase.ParentDrone) { queueDrones.Enqueue(d); continue; }
            buildHelpers.Add(d);
        }

        foreach (var d in buildHelpers)
        {
            d.SetBase(activeBuild.transform);
            d.SetHome(activeBuild); //теперь помощники сдают ресурс в стройку
        }
    }

    private void ReturnHelpersToMain()
    {
        foreach (var d in buildHelpers)
        {
            if (d == null) continue;
            d.Initialize(mainBase.Root, mainBase.Waypoints);
            d.SetBase(mainBase.Root);
            d.SetHome(mainBase.Counter); //снова сдаём в Counter главной базы
        }
        buildHelpers.Clear();
    }

    private void EnsureMainRoles()
    {
        if (mainBase.ParentDrone != null && mainBase.HelperDrones.Count >= 2) return;

        // собираем всех «штатных» дронов, которых знаем у основной базы
        var roster = new List<Drone>();

        // стартовые из инспектора
        if (drones != null)
        {
            foreach (var d in drones) if (d != null) roster.Add(d);
        }

        // дроны, созданные спавном для основной
        foreach (var dr in FindObjectsOfType<Drone>())
        {
            if (dr.GetHome() == mainBase.Root && !roster.Contains(dr))
                roster.Add(dr);
        }

        // назначаем роли по порядку появления
        roster.Sort((a, b) => a.GetInstanceID().CompareTo(b.GetInstanceID()));
        if (roster.Count > 0 && mainBase.ParentDrone == null)
            mainBase.ParentDrone = roster[0];

        mainBase.HelperDrones.Clear();
        for (int i = 1; i < roster.Count && mainBase.HelperDrones.Count < 2; i++)
            mainBase.HelperDrones.Add(roster[i]);
    }

    // -------------- counter ↔ base binding --------------
    private void RegisterBase(BaseData baseData)
    {
        if (baseData == null || baseData.Counter == null) return;

        baseData.Counter.AccumulateToMax = false;
        baseData.Counter.ResetToZero();

        baseData.Counter.MaxReached += () => OnCounterMaxReached(baseData);
        baseData.Counter.GameOver += OnGameOver;
        try { baseData.Counter.Changed += UpdateCountersHud; } catch { }

        counter2Base[baseData.Counter] = baseData;
    }

    private BaseData BuildBaseDataFromRoot(Transform root, string name)
    {
        var data = new BaseData
        {
            Name = name,
            Root = root,
            Scanner = root.GetComponentInChildren<Scaner>(true),
            Counter = root.GetComponentInChildren<Counter>(true),
            Spawn = root.Find("SpawnDrones") ?? root,
            Waypoints = ExtractWaypoints(root.Find("Waypoints")),
            CurrentDrones = 0
        };
        return data;
    }

    private Transform[] ExtractWaypoints(Transform holder)
    {
        if (holder == null) return Array.Empty<Transform>();
        var list = new List<Transform>();
        foreach (Transform t in holder) list.Add(t);
        return list.ToArray();
    }

    public void AddDrone(Drone drone)
    {
        // возвращаем в очередь свободных
        if (drone != null) queueDrones.Enqueue(drone);
    }

    // -------------- spawn ----------
    private void OnCounterMaxReached(BaseData baseData)
    {
        // база сама добирает до 3 дронов
        if (baseData.CurrentDrones >= 3)
        {
            baseData.Counter.AccumulateToMax = true;
            return;
        }

        // антидубли: защита от дребезга события
        if (baseData.SpawnInProgress) return;
        if (Time.time - baseData.LastSpawnTime < 0.25f) return;

        SpawnDroneForBase(baseData);

        if (baseData.CurrentDrones >= 3)
            baseData.Counter.AccumulateToMax = true;
    }

    private void SpawnDroneForBase(BaseData baseData)
    {
        if (dronePrefab == null || baseData.Spawn == null || baseData.Root == null) return;
        if (baseData.CurrentDrones >= 3) return;
        if (baseData.SpawnInProgress) return;

        baseData.SpawnInProgress = true;

        // сначала останавливаем накопление и сбрасываем счётчик, чтобы не прилетел ещё один MaxReached
        baseData.Counter.AccumulateToMax = false;
        baseData.Counter.ResetToZero();

        // Безопасная высота спавна (чтоб не проваливался)
        Vector3 pos = baseData.Spawn.position + Vector3.up * 0.4f;
        // Если есть groundMask — можно притянуть к земле:
        // if (Physics.Raycast(baseData.Spawn.position + Vector3.up * 5f, Vector3.down, out var hit, 20f, groundMask))
        //     pos = hit.point + Vector3.up * 0.4f;

        Debug.Log($"[Spawn] base={baseData.Name}, before={baseData.CurrentDrones}");

        var d = Instantiate(dronePrefab, pos, Quaternion.identity);
        d.Initialize(baseData.Root, baseData.Waypoints);
        d.SetHome(baseData.Counter); // ключевое — сдаём в Counter
        queueDrones.Enqueue(d);

        baseData.CurrentDrones++;
        baseData.LastSpawnTime = Time.time;
        baseData.SpawnInProgress = false;

        if (baseData == mainBase) EnsureMainRoles();
    }

    // -------------- misc ----------
    private void sendDrone(Drone drone, Transform resource)
    {
        drone.takeCommand(resource);
    }

    private void OnGameOver()
    {
        gameOverText.text = "GAME OVER!";
        gameOverText.gameObject.SetActive(true);
        Time.timeScale = 0;
    }

    // -------------- HUD ----------
    private void UpdateCountersHud()
    {
        if (countersText == null) return;

        string lineBuild = buildActive ? F(buildLabel, buildCurr, buildReq) : null;
        string lineMain = (mainBase?.Counter != null)
            ? F(mainLabel, mainBase.Counter.Current, mainBase.Counter.Max)
            : null;
        string lineNew = (newBase?.Counter != null)
            ? F(newLabel, newBase.Counter.Current, newBase.Counter.Max)
            : null;

        List<string> lines = new List<string>(3);
        if (lineBuild != null) lines.Add(lineBuild);
        if (lineMain != null) lines.Add(lineMain);
        if (lineNew != null) lines.Add(lineNew);

        countersText.text = lines.Count > 0 ? string.Join("\n", lines) : "-";
    }
}