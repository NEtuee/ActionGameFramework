using UnityEngine;

namespace GameFramework
{
public class GlobalTimer
{
    private double _currentGlobalTime = 0.0;
    private float _realDeltaTime = 0.0f;

    private float _timeStopScale = 0.0f;
    private float _timeStopRemainSeconds = 0.0f;
    private float _timeResumeDurationSeconds = 0.0f;
    private float _timeResumeElapsedSeconds = -1.0f;

    public float _deltaTimeScale { get; set; } = 1.0f;

    public float CurrentGlobalTimeF => (float)_currentGlobalTime;
    public double CurrentGlobalTime => _currentGlobalTime;

    public float ScaledDeltaTime => _realDeltaTime * _deltaTimeScale;
    public float UnscaledDeltaTime => _realDeltaTime;

    public bool IsTimeStopped => _timeStopRemainSeconds > 0.0f;
    public bool IsResumingTimeScale => _timeResumeElapsedSeconds >= 0.0f;

    public void RequestTimeStop(float timeScale, float durationSeconds, float resumeSeconds)
    {
        _timeStopScale = Mathf.Max(0.0f, timeScale);
        _timeStopRemainSeconds = Mathf.Max(0.0f, durationSeconds);
        _timeResumeDurationSeconds = Mathf.Max(0.0f, resumeSeconds);
        _timeResumeElapsedSeconds = -1.0f;

        _deltaTimeScale = _timeStopScale;

        if (_timeStopRemainSeconds <= 0.0f)
        {
            if (_timeResumeDurationSeconds <= 0.0f)
                _deltaTimeScale = 1.0f;
            else
                _timeResumeElapsedSeconds = 0.0f;
        }
    }

    public void OnUpdateTimer(float realDeltaTime)
    {
        _realDeltaTime = realDeltaTime;
        _currentGlobalTime += realDeltaTime;

        if (_timeStopRemainSeconds > 0.0f)
        {
            _deltaTimeScale = _timeStopScale;
            _timeStopRemainSeconds -= realDeltaTime;

            if (_timeStopRemainSeconds <= 0.0f)
            {
                _timeStopRemainSeconds = 0.0f;

                if (_timeResumeDurationSeconds <= 0.0f)
                    _deltaTimeScale = 1.0f;
                else
                    _timeResumeElapsedSeconds = 0.0f;
            }
        }
        else if (_timeResumeElapsedSeconds >= 0.0f)
        {
            if (_timeResumeDurationSeconds <= 0.0f)
            {
                _deltaTimeScale = 1.0f;
                _timeResumeElapsedSeconds = -1.0f;
                return;
            }

            _timeResumeElapsedSeconds += realDeltaTime;
            float t = Mathf.Clamp01(_timeResumeElapsedSeconds / _timeResumeDurationSeconds);
            _deltaTimeScale = Mathf.Lerp(_timeStopScale, 1.0f, t);

            if (t >= 1.0f)
            {
                _deltaTimeScale = 1.0f;
                _timeResumeElapsedSeconds = -1.0f;
            }
        }
    }
}
}