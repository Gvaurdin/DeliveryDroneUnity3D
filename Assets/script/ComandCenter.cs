using System;
using System.Collections;
using System.Collections.Generic;
using UnityEditor.Search;
using UnityEngine;

public class CommandCenter : MonoBehaviour
{
    [SerializeField] Scaner scaner;
    [SerializeField] Drone[] drones;
    
    private const KeyCode scanKey = KeyCode.UpArrow;
    private Queue<Drone> queueDrones = new Queue<Drone>();
    private Queue<Resource> queueResorces = new Queue<Resource>();
    private Transform target;

    private void Awake()
    {
        for (int i = 0; i < drones.Length; i++)
        {
            queueDrones.Enqueue(drones[i]);
        }
    }

    private void Update()
    {
        if (Input.GetKeyDown(scanKey))
        {
            queueResorces = scaner.Scan(queueResorces);
        }

        if (queueDrones.Count > 0)
        {
            target = queueResorces.Count > 0 ? queueResorces.Dequeue().transform : null;
            if (target != null)
            {
                sendDrone(queueDrones.Dequeue(), target);
            }
        }
    }

    private void sendDrone(Drone drone, Transform resorce)
    {
        drone.takeCommand(resorce);
    }

    public void AddDrone(Drone drone)
    {
        queueDrones.Enqueue(drone);
    }
}
