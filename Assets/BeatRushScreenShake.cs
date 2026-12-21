using UnityEngine;

internal sealed class BeatRushScreenShake
{
    private const float BeatDuration = .5f;
    private const float BeatStrength = 1.7f;
    private const float BeatDecay = .12f;
    private float impactTime = float.NegativeInfinity;
    private float impactStrength;
    private float impactDuration;

    public void Reset()
    {
        impactTime = float.NegativeInfinity;
        impactStrength = 0;
        impactDuration = 0;
    }

    public void Kick(float time, float strength, float duration)
    {
        // A cross-pattern or three simultaneous cannons should feel like one hit.
        if (Mathf.Abs(time - impactTime) < .001f)
        {
            impactStrength = Mathf.Max(impactStrength, strength);
            impactDuration = Mathf.Max(impactDuration, duration);
            return;
        }

        impactTime = time;
        impactStrength = strength;
        impactDuration = duration;
    }

    public Vector2 Offset(float time, float combatTime)
    {
        if (combatTime < 0)
            return Vector2.zero;

        float phase = Mathf.Repeat(combatTime, BeatDuration);
        float beatFade = Mathf.Clamp01(1 - phase / BeatDecay);
        float beat = BeatStrength * beatFade * beatFade;
        Vector2 offset = new Vector2(Mathf.Sin(phase * 63 + .45f), Mathf.Cos(phase * 82)) * beat;

        float elapsed = time - impactTime;
        if (elapsed >= 0 && elapsed < impactDuration)
        {
            float fade = 1 - elapsed / impactDuration;
            float strength = impactStrength * fade * fade;
            offset += new Vector2(Mathf.Sin(elapsed * 75 + .78f), Mathf.Cos(elapsed * 91)) * strength;
        }
        return offset;
    }
}
