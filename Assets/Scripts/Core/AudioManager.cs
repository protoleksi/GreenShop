using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GreenShop
{
    /// <summary>
    /// WebGL-совместимый менеджер аудио (зацикленный BGM + SFX с вариацией pitch + автозапуск при первом клике + Mute в PlayerPrefs).
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        public const string MutePrefsKey = "greenshop_muted";

        [Header("Конфигурация")]
        [SerializeField] private AudioConfig config;

        [Header("Источники звука")]
        [SerializeField] private AudioSource bgmSource;
        [SerializeField] private AudioSource sfxSource;

        [Header("Кнопка Mute в HUD")]
        [SerializeField] private Button muteButton;
        [SerializeField] private Image muteButtonBg;
        [SerializeField] private TMP_Text muteButtonLabel;
        [SerializeField] private Color unmutedColor = new Color(0.95f, 0.90f, 0.78f, 0.96f);
        [SerializeField] private Color mutedColor = new Color(0.68f, 0.62f, 0.56f, 0.88f);

        private bool isMuted;
        private bool eventsSubscribed;

        public bool IsMuted => isMuted;
        public AudioConfig Config => config;

        public event Action<bool> MuteChanged;
        public event Action<string> ClipPlayed;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            EnsureAudioSources();

            isMuted = PlayerPrefs.GetInt(MutePrefsKey, 0) == 1;
            ApplyMuteState();
        }

        private void OnEnable()
        {
            SubscribeEvents();
            if (muteButton != null)
            {
                muteButton.onClick.RemoveListener(ToggleMute);
                muteButton.onClick.AddListener(ToggleMute);
            }
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
            if (muteButton != null)
            {
                muteButton.onClick.RemoveListener(ToggleMute);
            }
        }

        private void Start()
        {
            TryStartBgm();
            RefreshMuteButtonUI();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            // Политика автоплея WebGL: если BGM ещё не играет, запускаем при первом пользовательском вводе
            if (!isMuted && config != null && config.BgmMain != null && bgmSource != null && !bgmSource.isPlaying)
            {
                bool hasUserGesture =
                    (Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame)) ||
                    (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) ||
                    (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame);

                if (hasUserGesture)
                {
                    TryStartBgm();
                }
            }
        }

        public void SetupReferences(AudioConfig audioConfig, Button muteBtn, Image muteBg, TMP_Text muteTxt)
        {
            config = audioConfig;
            muteButton = muteBtn;
            muteButtonBg = muteBg;
            muteButtonLabel = muteTxt;
            EnsureAudioSources();
            RefreshMuteButtonUI();
        }

        public void ToggleMute()
        {
            SetMuted(!isMuted);
            if (!isMuted)
            {
                PlayButtonClick();
            }
        }

        public void SetMuted(bool muted)
        {
            isMuted = muted;
            PlayerPrefs.SetInt(MutePrefsKey, isMuted ? 1 : 0);
            PlayerPrefs.Save();

            ApplyMuteState();
            if (!isMuted)
            {
                TryStartBgm();
            }

            RefreshMuteButtonUI();
            MuteChanged?.Invoke(isMuted);
        }

        public void PlayButtonClick()
        {
            PlaySfx(config != null ? config.SfxButton : null, false);
        }

        public void PlaySfx(AudioClip clip, bool randomizePitch = true)
        {
            if (clip == null) return;

            ClipPlayed?.Invoke(clip.name);

            if (isMuted || sfxSource == null) return;

            float pitch = 1f;
            if (randomizePitch && config != null)
            {
                pitch = UnityEngine.Random.Range(config.PitchMin, config.PitchMax);
            }

            sfxSource.pitch = pitch;
            float vol = config != null ? config.SfxVolume : 0.85f;
            sfxSource.PlayOneShot(clip, vol);
        }

        public void TryStartBgm()
        {
            if (isMuted || config == null || config.BgmMain == null || bgmSource == null) return;

            if (bgmSource.clip != config.BgmMain)
            {
                bgmSource.clip = config.BgmMain;
            }
            bgmSource.loop = true;
            bgmSource.volume = config.BgmVolume;

            if (!bgmSource.isPlaying)
            {
                bgmSource.Play();
            }
        }

        private void EnsureAudioSources()
        {
            if (bgmSource == null)
            {
                bgmSource = gameObject.AddComponent<AudioSource>();
            }
            bgmSource.playOnAwake = false;
            bgmSource.loop = true;
            bgmSource.spatialBlend = 0f;

            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
            }
            sfxSource.playOnAwake = false;
            sfxSource.loop = false;
            sfxSource.spatialBlend = 0f;
        }

        private void ApplyMuteState()
        {
            if (bgmSource != null) bgmSource.mute = isMuted;
            if (sfxSource != null) sfxSource.mute = isMuted;
        }

        private void RefreshMuteButtonUI()
        {
            if (muteButtonLabel != null)
            {
                muteButtonLabel.text = isMuted ? "Звук: Выкл" : "Звук: Вкл";
                muteButtonLabel.color = isMuted
                    ? new Color(0.96f, 0.94f, 0.90f, 1f)
                    : new Color(0.24f, 0.16f, 0.09f, 1f);
            }

            if (muteButtonBg != null)
            {
                muteButtonBg.color = isMuted ? mutedColor : unmutedColor;
            }
        }

        private void SubscribeEvents()
        {
            if (eventsSubscribed) return;
            eventsSubscribed = true;

            PlantEvents.Planted += OnPlanted;
            PlantEvents.Watered += OnWatered;
            PlantEvents.Fertilized += OnFertilized;
            PlantEvents.Harvested += OnHarvested;
            PlantEvents.Sold += OnSold;
            InteractionController.HandItemChanged += OnHandItemChanged;
            UpgradeManager.AnyUpgradePurchased += OnUpgradePurchased;
        }

        private void UnsubscribeEvents()
        {
            if (!eventsSubscribed) return;
            eventsSubscribed = false;

            PlantEvents.Planted -= OnPlanted;
            PlantEvents.Watered -= OnWatered;
            PlantEvents.Fertilized -= OnFertilized;
            PlantEvents.Harvested -= OnHarvested;
            PlantEvents.Sold -= OnSold;
            InteractionController.HandItemChanged -= OnHandItemChanged;
            UpgradeManager.AnyUpgradePurchased -= OnUpgradePurchased;
        }

        private void OnPlanted(GridCell cell, PlantData plant) => PlaySfx(config?.SfxPlant);
        private void OnWatered(GridCell cell, PlantData plant) => PlaySfx(config?.SfxWater);
        private void OnFertilized(GridCell cell, PlantData plant) => PlaySfx(config?.SfxFertilize);
        private void OnHarvested(GridCell cell, PlantData plant) => PlaySfx(config?.SfxHarvest);

        private void OnHandItemChanged(ItemInHand item)
        {
            if (config == null) return;
            switch (item.Type)
            {
                case HandItemType.WateringCan:
                    PlaySfx(config.SfxPickWateringCan);
                    break;
                case HandItemType.Seed:
                case HandItemType.Fertilizer:
                    PlaySfx(config.SfxPickPack);
                    break;
            }
        }

        private void OnSold(PlantData plant, int coinsEarned, int xpEarned)
        {
            if (config == null) return;
            AudioClip clip = coinsEarned >= config.BigSaleThreshold ? config.SfxCoinsBig : config.SfxCoinsSmall;
            PlaySfx(clip);
        }

        private void OnUpgradePurchased(UpgradeItem item)
        {
            PlaySfx(config?.SfxUpgrade, false);
        }
    }
}
