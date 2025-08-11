using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Scaner))]
public class BuildSite : MonoBehaviour
{
    [SerializeField] private int required = 10;
    [SerializeField] private Text uiText;
    [SerializeField] private Renderer rend;
    [SerializeField] private Material redMaterial;

    public event Action<BuildSite> Completed;
    public event Action<int, int> ProgressChanged;

    private int _count;
    public bool IsComplete => _count >= required;
    public int Required => required;
    public int Count => _count;

    public Scaner SiteScanner { get; private set; }

    private void Awake()
    {
        SiteScanner = GetComponent<Scaner>();
        UpdateUI();
        ProgressChanged?.Invoke(_count, required);
    }

    public void ReceiveResource()
    {
        if (IsComplete) return;
        _count++;
        UpdateUI();
        ProgressChanged?.Invoke(_count, required);
        if (_count >= required) Complete();
    }

    private void UpdateUI()
    {
        string s = $"{_count}/{required}";
        if (uiText != null) uiText.text = s;
    }

    private void Complete()
    {
        if (rend != null && redMaterial != null)
            rend.material = redMaterial;
        Completed?.Invoke(this);
    }
}