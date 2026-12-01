using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public class BackgroundMusic : MonoBehaviour
{
    public static BackgroundMusic Instance { get; private set; }

    [SerializeField] private AudioClip musicClip;
    [SerializeField, Range(0f, 1f)] private float volume = 0.28f;

    private AudioSource source;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        source = GetComponent<AudioSource>();
        source.clip = musicClip;
        source.ignoreListenerVolume = true;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
    }

    private void OnEnable()
    {
        if (Instance != this) return;
        GameAudioSettings.Changed += ApplyVolume;
        ApplyVolume();
    }

    private void Start()
    {
        if (Instance == this && source.clip != null)
            source.Play();
    }

    private void OnDisable()
    {
        GameAudioSettings.Changed -= ApplyVolume;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void ApplyVolume()
    {
        source.volume = GameAudioSettings.Master * GameAudioSettings.Music * volume;
    }
}
