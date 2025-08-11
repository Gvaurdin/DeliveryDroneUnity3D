// Assets/Scripts/Counter.cs
using System;
using UnityEngine;
using UnityEngine.UI;

public class Counter : MonoBehaviour
{
    [SerializeField] private Text _text;
    [SerializeField] private int maxScore = 20;
    [SerializeField] private int needForDrone = 3;

    private int _counter;
    private bool _gameOverTriggered; // почему: не слать GameOver многократно

    public event Action MaxReached;   // спавн дрона
    public event Action GameOver;     // конец игры
    public event Action Changed;      // для HUD

    public int Current => _counter;
    public int Max => maxScore;

    public bool AccumulateToMax { get; set; } = false;

    public void CounterAdd(int amount = 1)
    {
        if (amount <= 0) return;

        if (!AccumulateToMax)
        {
            _counter += amount;

            int guard = 64;
            while (!AccumulateToMax && _counter >= needForDrone && guard-- > 0)
            {
                _counter -= needForDrone;                 // почему: исключить уход в минус при внешних сбросах
                if (_counter < 0) _counter = 0;

                Debug.Log($"[Counter] MaxReached on '{name}', afterSub={_counter}, need={needForDrone}"); // почему: наблюдать поток событий
                MaxReached?.Invoke();                     // обработчик может переключить режим
            }

            UpdateUI();
            return;
        }

        int before = _counter;
        _counter = Mathf.Min(_counter + amount, maxScore);

        if (_counter >= maxScore && !_gameOverTriggered)
        {
            _gameOverTriggered = true;
            GameOver?.Invoke();
        }

        if (_counter != before) UpdateUI();
    }

    public void ResetToZero()
    {
        _counter = 0;
        _gameOverTriggered = false;
        UpdateUI();
    }

    public void SetAccumulateMode(bool on)
    {
        AccumulateToMax = on;
        // почему: при включении режима до Max — не теряем уже накопленное
        UpdateUI();
    }

    private void UpdateUI()
    {
        if (_text != null) _text.text = _counter.ToString();
        Changed?.Invoke();
    }
}
