using System.Collections;
using UnityEngine;

public class BaseAnimationAudioHandler : MonoBehaviour
{
    [SerializeField] protected Animator _animator;
    [SerializeField] protected float[] _walkStepRatios = new float[] { 0.25f, 0.75f };
    [SerializeField] protected float[] _runStepRatios = new float[] { 0.25f, 0.75f };
    [SerializeField] protected float _fallRatio = 0.5f;
    [SerializeField] private int _waitSoundChance = 5;
    [SerializeField] private int _runBreathChance = 5;
    public int WaitSoundChance { get { return _waitSoundChance; } }
    public int RunBreathChance { get { return _runBreathChance; } }
    public float[] WalkStepRatios { get { return _walkStepRatios; } }
    public float[] RunStepRatios { get { return _runStepRatios; } }
    public float FallRatio { get { return _fallRatio; } }

    private void Start() {
        Initialize();
    }

    public void PlaySound(ItemSoundEvent soundEvent) {
        AudioPacketServices.Audio.PlayItemSound(soundEvent, transform.position);
    }

    protected virtual void Initialize() {
        if (_animator == null) {
            _animator = GetComponent<Animator>();
        }
        if (GetComponent<AnimNotifyPlayback>() == null)
            gameObject.AddComponent<AnimNotifyPlayback>();
    }
}
