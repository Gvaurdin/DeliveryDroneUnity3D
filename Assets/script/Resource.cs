using UnityEngine;

public class Resource : MonoBehaviour
{
    private bool _isChecked = false;

    public bool CheckResource()
    {
        return _isChecked;
    }

    public void takedResources()
    {
        _isChecked = true;
    }

}
