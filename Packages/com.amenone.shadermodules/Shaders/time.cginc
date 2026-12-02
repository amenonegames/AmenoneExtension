#ifndef AMENONE_TIME_INCLUEDED
#define AMENONE_TIME_INCLUEDED
static const float TIME_TWO_PI = 6.28318530717959;
static const float TIME_MIN_PERIOD = 1e-6;

float _amenone_away_from_zero(float x, float minMagnitude)
{
    return abs(x) < minMagnitude ? (x < 0.0 ? -minMagnitude : minMagnitude) : x;
}

float _time_wrap_angle(float angle)
{
    return angle - TIME_TWO_PI * floor(angle / TIME_TWO_PI);
}

float get_framed_time( float frameInterval )
{
    float frame = floor(_Time.y / _amenone_away_from_zero(frameInterval, TIME_MIN_PERIOD));
    return frame;
}

// in: float 中心値, float 振幅, float 角速度（rad/s）  out: float 時間とともに中心値のまわりを正弦波で揺れる値
float oscillate_by_time(float center, float amplitude, float speed)
{
    return center + amplitude * sin(_time_wrap_angle(_Time.y * speed));
}

// in: float 1 秒あたりの増加量, float 周期  out: float 時間とともに増え、周期で 0 に戻る値
float cycle_by_time(float rate, float period)
{
    return fmod(_Time.y * rate, _amenone_away_from_zero(period, TIME_MIN_PERIOD));
}
#endif