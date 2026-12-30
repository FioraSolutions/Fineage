using UnityEngine;

/// <summary>
/// Lets a skill cast visual finish after its session ended (supersede / run complete) without blocking the next cast (#3052).
/// </summary>
public sealed class SkillCastVisualOutlive : MonoBehaviour
{
    float _stopAfterRealtime = -1f;

    public static void AttachIfNeeded(GameObject visualRoot, float presentationLifeSeconds)
    {
        if (visualRoot == null || presentationLifeSeconds <= 0f)
        {
            return;
        }

        SkillCastVisualOutlive tracker = visualRoot.GetComponent<SkillCastVisualOutlive>();
        if (tracker == null)
        {
            tracker = visualRoot.AddComponent<SkillCastVisualOutlive>();
        }

        tracker._stopAfterRealtime = Time.realtimeSinceStartup + presentationLifeSeconds;
    }

    void Update()
    {
        if (_stopAfterRealtime > 0f && Time.realtimeSinceStartup >= _stopAfterRealtime)
        {
            Destroy(gameObject);
            return;
        }

        if (ParticleEmitterV2.TryAllComplete(transform, out bool anyEnabled) && anyEnabled)
        {
            Destroy(gameObject);
        }
    }
}