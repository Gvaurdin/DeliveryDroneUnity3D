using System.Collections.Generic;
using UnityEngine;

public class Scaner : MonoBehaviour
{
    [SerializeField] private float _scanRadius = 20;

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        // Gizmos.DrawSphere(transform.position, _scanRadius);

        Gizmos.DrawWireSphere(transform.position, _scanRadius);

    }

    public Queue<Resource> Scan(Queue<Resource> resources)
    {
        Collider[] _hits = Physics.OverlapSphere(transform.position, _scanRadius);
        for (int i = 0; i < _hits.Length; i++)
        {
            if (_hits[i].TryGetComponent(out Resource resource))
            {
                if (resource.CheckResource() == false)
                {
                    resources.Enqueue(resource);
                    resource.takedResources();
                }
            }
        }
        return resources;
    }
}
