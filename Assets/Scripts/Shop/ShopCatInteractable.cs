using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GreenShop
{
    /// <summary>
    /// Интерактивный спящий кот в Торговом зале (Этап 7.9):
    /// При клике проигрывает мурчание (AudioManager.PlayCatPurr) и показывает уютный отклик,
    /// защищён от спама строгим кулдауном (10 сек из AudioConfig.CatPurrCooldown).
    /// </summary>
    public class ShopCatInteractable : MonoBehaviour, IPointerClickHandler
    {
        [Header("Конфигурация и визуал")]
        [SerializeField] private AudioConfig audioConfig;
        [SerializeField] private RectTransform catVisual;
        [SerializeField] private TMP_Text purrFeedbackText;

        private float lastPurrUnscaledTime = -999f;
        private Vector3 baseScale = Vector3.one;
        private Vector2 baseFeedbackPos;
        private Coroutine reactionRoutine;
        private ZoneCameraController cachedCamCtrl;

        public float CooldownSeconds => audioConfig != null ? Mathf.Max(0.1f, audioConfig.CatPurrCooldown) : 10f;
        public bool CanPurr => (Time.unscaledTime - lastPurrUnscaledTime) >= CooldownSeconds;
        public float RemainingCooldown => Mathf.Max(0f, CooldownSeconds - (Time.unscaledTime - lastPurrUnscaledTime));

        private void Awake()
        {
            if (catVisual == null) catVisual = GetComponent<RectTransform>();
            if (catVisual != null) baseScale = catVisual.localScale;
            if (purrFeedbackText != null)
            {
                baseFeedbackPos = purrFeedbackText.rectTransform.anchoredPosition;
                purrFeedbackText.gameObject.SetActive(false);
            }
        }

        public void SetupReferences(AudioConfig cfg, RectTransform visual, TMP_Text feedbackTmp)
        {
            audioConfig = cfg;
            catVisual = visual;
            purrFeedbackText = feedbackTmp;
            if (catVisual != null) baseScale = catVisual.localScale;
            if (purrFeedbackText != null)
            {
                baseFeedbackPos = purrFeedbackText.rectTransform.anchoredPosition;
                purrFeedbackText.gameObject.SetActive(false);
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;
            TryPetCat();
        }

        public bool TryPetCat()
        {
            if (cachedCamCtrl == null)
            {
                cachedCamCtrl = FindAnyObjectByType<ZoneCameraController>();
            }

            if (cachedCamCtrl != null && Application.isPlaying)
            {
                if (cachedCamCtrl.CurrentZoneIndex != ZoneCameraController.ZoneShop || cachedCamCtrl.IsMoving)
                {
                    return false;
                }
            }

            if (!CanPurr)
            {
                return false;
            }

            lastPurrUnscaledTime = Time.unscaledTime;
            AudioManager.Instance?.PlayCatPurr();
            PlayVisualReaction();
            return true;
        }

        public void AdvanceCooldownForTest(float seconds)
        {
            lastPurrUnscaledTime -= seconds;
        }

        private void PlayVisualReaction()
        {
            if (Application.isPlaying && gameObject.activeInHierarchy)
            {
                if (reactionRoutine != null) StopCoroutine(reactionRoutine);
                reactionRoutine = StartCoroutine(PurrReactionRoutine());
            }
            else if (purrFeedbackText != null)
            {
                purrFeedbackText.text = "мур~";
                purrFeedbackText.alpha = 1f;
                purrFeedbackText.gameObject.SetActive(true);
            }
        }

        private IEnumerator PurrReactionRoutine()
        {
            if (purrFeedbackText != null)
            {
                purrFeedbackText.text = "мур~";
                purrFeedbackText.rectTransform.anchoredPosition = baseFeedbackPos;
                purrFeedbackText.alpha = 1f;
                purrFeedbackText.gameObject.SetActive(true);
            }

            float duration = 1.1f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                if (catVisual != null)
                {
                    float pulse = t < 0.35f ? Mathf.Sin((t / 0.35f) * Mathf.PI) * 0.05f : 0f;
                    catVisual.localScale = baseScale * (1f + pulse);
                }

                if (purrFeedbackText != null)
                {
                    purrFeedbackText.rectTransform.anchoredPosition = baseFeedbackPos + new Vector2(0f, t * 28f);
                    purrFeedbackText.alpha = 1f - Mathf.Pow(t, 1.8f);
                }

                yield return null;
            }

            if (catVisual != null) catVisual.localScale = baseScale;
            if (purrFeedbackText != null)
            {
                purrFeedbackText.rectTransform.anchoredPosition = baseFeedbackPos;
                purrFeedbackText.gameObject.SetActive(false);
            }
            reactionRoutine = null;
        }
    }
}
