using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Drone : MonoBehaviour
{
    [SerializeField] float _speed;
    [SerializeField] Transform _base;
    [SerializeField] Transform[] _wayPoints;
    [SerializeField] Transform cargoPlace;

    private int currentWayPont = 0;
    private bool _isHaveCommand = false;
    private bool _isHaveResource =false;
    private Transform _target;
    private Resource tempResource;


    private void Update()
    {
        if (_isHaveCommand)
        {
            moveTarget(_target);
        }
        else
        {
            if (_isHaveResource)
            {
                moveTarget(_base);
            }
            else
            {
                freeMove();
            }
        }

    }

    private void freeMove()
    {
        transform.position = Vector3.MoveTowards(
            transform.position,
            _wayPoints[currentWayPont].position,
            _speed * Time.deltaTime
        );
        transform.LookAt(_wayPoints[currentWayPont].position);
    }

    private void moveTarget(Transform target)
    {
        transform.position = Vector3.MoveTowards(
            transform.position,
            target.position,
            _speed * Time.deltaTime
        );
        transform.LookAt(target.position);
    }

    private void OnTriggerEnter(Collider other)
    {
        if(other.gameObject.TryGetComponent(out Point point))
        {
            currentWayPont = ++currentWayPont % _wayPoints.Length;
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.TryGetComponent(out CommandCenter commandCenter))
        {
            // реализорвать разгрузку ресурса, сбрасывать параметр _isHaveResource
            // и возвращаемся в очередь
            UnloadCargo();
            commandCenter.AddDrone(this);
        }
        else if (collision.gameObject.TryGetComponent(out Resource resource))
        {
            // загружаем ресурс, устанавливаем _isshaveres == true
            if(_target != null && resource.transform.position == _target.position)
            {
                LoadCargo(resource);
            }
        }
    }

    //private void UnloadCargo()
    //{
    //    foreach (Transform child in transform)
    //    {
    //        if(child.gameObject.TryGetComponent(out Resource resource))
    //        {
    //            tempResource = resource;
    //        }
    //    }

    //    tempResource.transform.parent = null;
    //    _isHaveResource = false;
    //    _target = null;
    //    Destroy( tempResource );
    //}

    private void UnloadCargo()
    {
        tempResource = null;

        foreach (Transform child in cargoPlace) // ищем среди детей cargoPlace!
        {
            if (child.gameObject.TryGetComponent(out Resource resource))
            {
                tempResource = resource;
                break;
            }
        }

        if (tempResource != null)
        {
            // Вернуть физику, если нужно
            Rigidbody rb = tempResource.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = false;
                rb.detectCollisions = true;
            }

            tempResource.transform.parent = null;

            Destroy(tempResource.gameObject);
            tempResource = null;
        }

        _isHaveResource = false;
        _target = null;
    }

    //private void LoadCargo(Resource resource)
    //{
    //    resource.transform.SetParent(this.transform);
    //    resource.transform.position = cargoPlace.position;
    //    _isHaveResource = true;
    //    _isHaveCommand = false;

    //}

    private void LoadCargo(Resource resource)
    {
        // Сначала делаем ресурс дочерним cargoPlace!
        resource.transform.SetParent(cargoPlace);

        // Сброс локальных координат — чтобы оказался ровно в позиции cargoPlace
        resource.transform.localPosition = Vector3.zero;
        resource.transform.localRotation = Quaternion.identity;

        // Отключаем физику у ресурса, чтобы не "брыкался"
        Rigidbody rb = resource.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.detectCollisions = false;
        }

        _isHaveResource = true;
        _isHaveCommand = false;
    }

    public void takeCommand(Transform resource)
    {
        _target = resource;
        _isHaveCommand = true;
    }
}
