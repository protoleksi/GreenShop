using UnityEngine;

namespace GreenShop
{
    /// <summary>
    /// Конфигурация аудиосистемы (BGM + SFX + пороги громкости и питча).
    /// </summary>
    [CreateAssetMenu(fileName = "AudioConfig", menuName = "GreenShop/Конфиг аудио (AudioConfig)")]
    public class AudioConfig : ScriptableObject
    {
        [Header("Фоновая музыка (BGM)")]
        [SerializeField] private AudioClip bgmMain;
        [SerializeField, Range(0f, 1f)] private float bgmVolume = 0.30f;

        [Header("Громкость и вариация SFX")]
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.85f;
        [SerializeField, Range(0f, 1f)] private float buttonVolumeScale = 0.72f;
        [SerializeField, Range(0.8f, 1f)] private float pitchMin = 0.96f;
        [SerializeField, Range(1f, 1.2f)] private float pitchMax = 1.04f;
        [SerializeField, Min(1)] private int bigSaleThreshold = 30;

        [Header("Игровые звуки (SFX)")]
        [SerializeField] private AudioClip sfxPlant;
        [SerializeField] private AudioClip sfxWater;
        [SerializeField] private AudioClip sfxFertilize;
        [SerializeField] private AudioClip sfxHarvest;
        [SerializeField] private AudioClip sfxPickWateringCan;
        [SerializeField] private AudioClip sfxPickPack;
        [SerializeField] private AudioClip sfxCoinsSmall;
        [SerializeField] private AudioClip sfxCoinsBig;
        [SerializeField] private AudioClip sfxUpgrade;
        [SerializeField] private AudioClip sfxButton;

        [Header("Интерактивный кот (Этап 7.9)")]
        [SerializeField] private AudioClip sfxCatPurr;
        [SerializeField, Min(1f)] private float catPurrCooldown = 10f;
        [SerializeField, Range(0.5f, 3f)] private float catPurrVolumeScale = 1.35f;

        public AudioClip BgmMain => bgmMain;
        public float BgmVolume => bgmVolume;
        public float SfxVolume => sfxVolume;
        public float ButtonVolumeScale => buttonVolumeScale;
        public float PitchMin => pitchMin;
        public float PitchMax => pitchMax;
        public int BigSaleThreshold => bigSaleThreshold;

        public AudioClip SfxPlant => sfxPlant;
        public AudioClip SfxWater => sfxWater;
        public AudioClip SfxFertilize => sfxFertilize;
        public AudioClip SfxHarvest => sfxHarvest;
        public AudioClip SfxPickWateringCan => sfxPickWateringCan;
        public AudioClip SfxPickPack => sfxPickPack;
        public AudioClip SfxCoinsSmall => sfxCoinsSmall;
        public AudioClip SfxCoinsBig => sfxCoinsBig;
        public AudioClip SfxUpgrade => sfxUpgrade;
        public AudioClip SfxButton => sfxButton;
        public AudioClip SfxCatPurr => sfxCatPurr;
        public float CatPurrCooldown => catPurrCooldown;
        public float CatPurrVolumeScale => catPurrVolumeScale;
    }
}
