using UnityEngine;

public static class HuntFxAfterglow
{
    public static float Linear(float elapsed, float life, float baseAlpha)
    {
        if (life <= 0f) return 0f;
        return baseAlpha * Mathf.Clamp01(1f - elapsed / life);
    }

    public static float Alpha(float elapsed, float life, float baseAlpha, float hold, float timeMul)
    {
        if (life <= 0f) return 0f;
        hold = Mathf.Clamp(hold, 0f, life);
        if (elapsed <= hold) return Linear(elapsed, life, baseAlpha);
        float mul = Mathf.Clamp(timeMul, 0.05f, 1f);
        float tail = (life - hold) * mul;
        if (tail <= 0f) return 0f;
        float a0 = Linear(hold, life, baseAlpha);
        return a0 * TailFade((elapsed - hold) / (life - hold), mul);
    }

    public static float TailFade(float v, float timeMul)
    {
        if (v <= 0f) return 1f;
        float mul = Mathf.Clamp(timeMul, 0.05f, 1f);
        float u = v / mul;
        if (u >= 1f) return 0f;
        return Mathf.Pow(1f - u, 1f / mul);
    }

    public static float ParticleSpeed(bool on, float age, float hold, float timeMul)
    {
        if (!on || age < hold) return 1f;
        return 1f / Mathf.Clamp(timeMul, 0.05f, 1f);
    }

    public static float EndTime(float life, float hold, float timeMul)
    {
        hold = Mathf.Clamp(hold, 0f, Mathf.Max(0f, life));
        return hold + (Mathf.Max(0f, life) - hold) * Mathf.Clamp(timeMul, 0.05f, 1f);
    }
}
