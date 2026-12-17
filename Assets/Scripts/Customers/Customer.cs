using System;
using UnityEngine;

namespace GreenShop
{
    public enum CustomerState
    {
        Inactive,
        WalkingToCounter,
        WaitingAtCounter,
        Leaving
    }

    /// <summary>
    /// Компонент покупателя (Зона 0 — Торговый зал).
    /// Управляет движением, шаговой анимацией, направлением взгляда и состояниями.
    /// </summary>
    public class Customer : MonoBehaviour
    {
        private enum DeparturePhase
        {
            None,
            HappyHop,
            Turn,
            Walking
        }

        [Header("Визуализация")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private UnityEngine.UI.Image customerImage;
        [SerializeField] private Transform visualRoot;

        [Header("Настройки")]
        [SerializeField] private CustomerConfig config;

        private CustomerState state = CustomerState.Inactive;
        private Vector3 targetPosition;
        private Action onArrivalCallback;
        private Action onExitCallback;
        private float moveSpeed = 2.5f;
        private bool isHappy = false;
        private Sprite fallbackSprite;
        private Color visualColor = Color.white;
        private Color spriteBaseColor = Color.white;
        private Color imageBaseColor = Color.white;
        private Vector3 visualBasePosition;
        private Vector3 visualBaseScale = Vector3.one;
        private float currentSpeed;
        private float stepPhase;
        private float fadeElapsed;
        private float hopElapsed;
        private float flipElapsed;
        private float facingMultiplier = 1f;
        private DeparturePhase departurePhase;
        private RectTransform orderBubbleRect;

        public CustomerState State => state;
        public bool IsAtCounter => state == CustomerState.WaitingAtCounter;
        public bool IsHappy => isHappy;
        public SpriteRenderer Renderer => spriteRenderer;

        public event Action<bool> LeftShop;

        private void Awake()
        {
            if (visualRoot == null)
            {
                visualRoot = transform;
            }
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            OrderBubble orderBubble = FindAnyObjectByType<OrderBubble>(FindObjectsInactive.Include);
            orderBubbleRect = orderBubble != null ? orderBubble.transform as RectTransform : null;
            fallbackSprite = customerImage != null ? customerImage.sprite : spriteRenderer != null ? spriteRenderer.sprite : null;
            ApplyVisualLayout();
            visualBasePosition = visualRoot.localPosition;
            visualBaseScale = visualRoot.localScale;
            if (spriteRenderer != null)
            {
                spriteBaseColor = spriteRenderer.color;
            }
            if (customerImage != null)
            {
                imageBaseColor = customerImage.color;
            }
        }

        public void Initialize(CustomerConfig customerConfig)
        {
            config = customerConfig;
            if (config != null)
            {
                moveSpeed = config.MoveSpeed;
            }
            ApplyVisualLayout();
        }

        public void SetVisualColor(Color color)
        {
            visualColor = color;
            if (spriteRenderer != null)
            {
                spriteRenderer.color = color;
                spriteBaseColor = color;
            }
            if (customerImage != null)
            {
                customerImage.color = color;
                imageBaseColor = color;
            }
        }

        /// <summary>Появление у двери и движение к прилавку.</summary>
        public void WalkToCounter(Vector3 start, Vector3 counter, Action onArrived)
        {
            transform.position = start;
            targetPosition = counter;
            onArrivalCallback = onArrived;
            onExitCallback = null;
            state = CustomerState.WalkingToCounter;
            currentSpeed = 0f;
            stepPhase = 0f;
            fadeElapsed = 0f;
            hopElapsed = 0f;
            flipElapsed = 0f;
            departurePhase = DeparturePhase.None;
            SetFacingMultiplier(1f);
            isHappy = false;
            gameObject.SetActive(true);
            ApplyNextLook();
            SetVisualOpacity(0f);
        }

        /// <summary>Уход покупателя от прилавка к двери.</summary>
        public void Leave(Vector3 exit, bool happy, Action onExited)
        {
            targetPosition = exit;
            isHappy = happy;
            onExitCallback = onExited;
            state = CustomerState.Leaving;
            currentSpeed = 0f;
            hopElapsed = 0f;
            flipElapsed = 0f;
            departurePhase = happy && config != null && config.HopDuration > 0f
                ? DeparturePhase.HappyHop
                : DeparturePhase.Turn;
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            Vector3 direction = Vector3.zero;
            float distanceMoved = 0f;

            bool preparingDeparture = state == CustomerState.Leaving && departurePhase != DeparturePhase.Walking;
            if (preparingDeparture)
            {
                UpdateDeparturePhase(deltaTime);
            }
            else if (state == CustomerState.WalkingToCounter || state == CustomerState.Leaving)
            {
                Vector3 toTarget = targetPosition - transform.position;
                float distance = toTarget.magnitude;
                if (distance > 0f)
                {
                    direction = toTarget / distance;
                    UpdateSpeed(distance, deltaTime);
                    distanceMoved = Mathf.Min(distance, currentSpeed * deltaTime);
                    transform.position += direction * distanceMoved;
                }

                float strideLength = config != null ? config.StrideLength : 0f;
                if (strideLength > 0f)
                {
                    stepPhase += distanceMoved / strideLength;
                }
            }
            else
            {
                currentSpeed = 0f;
                SetVisualOpacity(1f);
            }

            if (state == CustomerState.WalkingToCounter || state == CustomerState.Leaving)
            {
                float remainingDistance = Vector3.Distance(transform.position, targetPosition);
                UpdateOpacity(deltaTime, remainingDistance);
                float arrivalSpeed = config != null ? config.ArrivalSpeedThreshold : 0f;
                bool canCompleteMovement = state == CustomerState.WalkingToCounter || departurePhase == DeparturePhase.Walking;
                if (canCompleteMovement && remainingDistance <= 0.02f && currentSpeed <= arrivalSpeed)
                {
                    CompleteMovement();
                }
            }

            UpdateVisual(direction, deltaTime);
        }

        private void UpdateDeparturePhase(float deltaTime)
        {
            if (departurePhase == DeparturePhase.HappyHop)
            {
                hopElapsed += deltaTime;
                if (config == null || hopElapsed >= config.HopDuration)
                {
                    departurePhase = DeparturePhase.Turn;
                    flipElapsed = 0f;
                }
                return;
            }

            if (departurePhase != DeparturePhase.Turn)
            {
                return;
            }

            float duration = config != null ? config.FlipDuration : 0f;
            if (duration <= 0f)
            {
                SetFacingMultiplier(-1f);
                departurePhase = DeparturePhase.Walking;
                return;
            }

            flipElapsed += deltaTime;
            float progress = Mathf.Clamp01(flipElapsed / duration);
            float easedProgress = progress * progress * (3f - 2f * progress);
            SetFacingMultiplier(Mathf.Lerp(1f, -1f, easedProgress));
            if (progress >= 1f)
            {
                SetFacingMultiplier(-1f);
                departurePhase = DeparturePhase.Walking;
            }
        }

        private void UpdateSpeed(float distance, float deltaTime)
        {
            float brakingTime = config != null ? config.BrakingTime : 0f;
            float targetSpeed = moveSpeed;
            if (brakingTime > 0f && distance <= moveSpeed * brakingTime)
            {
                targetSpeed = Mathf.Min(moveSpeed, distance / brakingTime);
            }

            float changeTime = targetSpeed < currentSpeed
                ? brakingTime
                : config != null ? config.AccelerationTime : 0f;
            if (changeTime > 0f)
            {
                currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, moveSpeed / changeTime * deltaTime);
            }
            else
            {
                currentSpeed = targetSpeed;
            }
        }

        private void UpdateOpacity(float deltaTime, float remainingDistance)
        {
            float fadeTime = config != null ? config.FadeTime : 0f;
            float opacity = 1f;
            if (state == CustomerState.WalkingToCounter)
            {
                fadeElapsed += deltaTime;
                if (fadeTime > 0f)
                {
                    opacity = Mathf.Clamp01(fadeElapsed / fadeTime);
                }
            }
            else if (state == CustomerState.Leaving && fadeTime > 0f)
            {
                opacity = Mathf.Clamp01(remainingDistance / (moveSpeed * fadeTime));
            }

            SetVisualOpacity(opacity);
        }

        private void UpdateVisual(Vector3 direction, float deltaTime)
        {
            if (visualRoot == null)
            {
                return;
            }

            bool walking = state == CustomerState.WalkingToCounter
                || state == CustomerState.Leaving && departurePhase == DeparturePhase.Walking;
            float movementWeight = walking && moveSpeed > 0f ? Mathf.Clamp01(currentSpeed / moveSpeed) : 0f;
            float bobHeight = config != null ? config.BobHeight : 0f;
            float bob = bobHeight * Mathf.Abs(Mathf.Sin(Mathf.PI * stepPhase)) * movementWeight;

            if (state == CustomerState.Leaving && departurePhase == DeparturePhase.HappyHop && config != null && config.HopDuration > 0f)
            {
                bob += config.HopHeight * Mathf.Sin(Mathf.PI * Mathf.Clamp01(hopElapsed / config.HopDuration));
            }

            if (visualRoot != transform)
            {
                Vector3 position = visualBasePosition;
                float parentScale = visualRoot.parent != null ? Mathf.Abs(visualRoot.parent.lossyScale.y) : 1f;
                if (parentScale > 0f)
                {
                    position.y += bob / parentScale;
                }
                visualRoot.localPosition = position;
            }

            float swayAngle = config != null ? config.SwayAngle : 0f;
            float leanAngle = config != null ? config.LeanAngle : 0f;
            float lean = -Mathf.Sign(direction.x) * leanAngle * movementWeight;
            float sway = Mathf.Sin(Mathf.PI * stepPhase) * swayAngle * movementWeight;
            float breathFrequency = config != null ? config.BreathFrequency : 0f;
            float breathAmount = config != null ? config.BreathAmount : 0f;
            float breathWave = Mathf.Sin(Time.time * 2f * Mathf.PI * breathFrequency);
            float breathingWeight = state == CustomerState.WaitingAtCounter ? 1f : state == CustomerState.Leaving ? 1f - movementWeight : 0f;
            float scaleY = 1f + breathAmount * breathWave * breathingWeight;
            Vector3 scale = visualBaseScale;
            scale.x *= facingMultiplier;
            scale.y *= scaleY;
            visualRoot.localScale = scale;

            float angle = state == CustomerState.WaitingAtCounter
                ? (config != null ? config.RestSwayAngle : 0f) * breathWave
                : lean + sway;
            angle = Mathf.Clamp(angle, -1f, 1f);
            visualRoot.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void SetFacingMultiplier(float multiplier)
        {
            facingMultiplier = multiplier;
            if (visualRoot == null)
            {
                return;
            }

            Vector3 scale = visualRoot.localScale;
            scale.x = visualBaseScale.x * facingMultiplier;
            visualRoot.localScale = scale;
        }

        private void ApplyNextLook()
        {
            Sprite look = config != null ? config.GetNextLook() : null;
            Sprite sprite = look != null ? look : fallbackSprite;
            Color color = look != null ? Color.white : visualColor;

            if (spriteRenderer != null)
            {
                spriteRenderer.sprite = sprite;
                spriteRenderer.color = color;
                spriteBaseColor = color;
            }
            if (customerImage != null)
            {
                customerImage.sprite = sprite;
                customerImage.color = color;
                imageBaseColor = color;
            }

            ApplyVisualLayout();
        }

        private void ApplyVisualLayout()
        {
            RectTransform rootRect = transform as RectTransform;
            if (rootRect == null)
            {
                return;
            }

            rootRect.pivot = new Vector2(0.5f, 0f);
            if (config != null)
            {
                Canvas canvas = rootRect.GetComponentInParent<Canvas>();
                Camera referenceCamera = canvas != null ? canvas.worldCamera : null;
                if (referenceCamera == null)
                {
                    referenceCamera = Camera.main;
                }
                if (referenceCamera == null)
                {
                    Debug.LogError("Customer height in reference pixels requires a scene camera.", this);
                    return;
                }

                float rootScale = Mathf.Abs(rootRect.lossyScale.y);
                Vector3 footViewportPosition = referenceCamera.WorldToViewportPoint(rootRect.position);
                Vector3 upViewportPosition = referenceCamera.WorldToViewportPoint(rootRect.position + Vector3.up);
                float pixelsPerWorldUnit = Mathf.Abs(upViewportPosition.y - footViewportPosition.y) * 1080f;
                if (rootScale <= 0f || pixelsPerWorldUnit <= 0f)
                {
                    Debug.LogError("Customer height could not be calculated from the reference camera scale.", this);
                    return;
                }

                float heightPixels = config.TargetHeight;
                if (orderBubbleRect == null)
                {
                    OrderBubble orderBubble = FindAnyObjectByType<OrderBubble>(FindObjectsInactive.Include);
                    orderBubbleRect = orderBubble != null ? orderBubble.transform as RectTransform : null;
                }
                if (orderBubbleRect != null)
                {
                    Vector3[] bubbleCorners = new Vector3[4];
                    orderBubbleRect.GetWorldCorners(bubbleCorners);
                    float bubbleBottomViewportY = referenceCamera.WorldToViewportPoint(bubbleCorners[0]).y;
                    float availableHeightPixels = (bubbleBottomViewportY - footViewportPosition.y) * 1080f;
                    heightPixels = Mathf.Min(heightPixels, availableHeightPixels - config.HeadGap);
                }

                if (heightPixels <= 0f)
                {
                    Debug.LogError("Customer target height leaves no room below the order bubble.", this);
                    return;
                }

                rootRect.sizeDelta = new Vector2(rootRect.sizeDelta.x, heightPixels / (pixelsPerWorldUnit * rootScale));
            }

            if (customerImage == null || customerImage.rectTransform == rootRect)
            {
                if (state == CustomerState.Inactive && visualRoot != null)
                {
                    visualBasePosition = visualRoot.localPosition;
                }
                return;
            }

            RectTransform imageRect = customerImage.rectTransform;
            imageRect.anchorMin = new Vector2(0.5f, 0f);
            imageRect.anchorMax = new Vector2(0.5f, 0f);
            imageRect.pivot = new Vector2(0.5f, 0f);
            float height = rootRect.rect.height;
            Sprite sprite = customerImage.sprite;
            float aspect = sprite != null && sprite.rect.height > 0f ? sprite.rect.width / sprite.rect.height : 1f;
            imageRect.sizeDelta = new Vector2(height * aspect, height);
            imageRect.anchoredPosition = Vector2.zero;
            if (state == CustomerState.Inactive && visualRoot != null)
            {
                visualBasePosition = visualRoot.localPosition;
            }
        }

        private void SetVisualOpacity(float opacity)
        {
            if (spriteRenderer != null)
            {
                Color color = spriteBaseColor;
                color.a *= opacity;
                spriteRenderer.color = color;
            }
            if (customerImage != null)
            {
                Color color = imageBaseColor;
                color.a *= opacity;
                customerImage.color = color;
            }
        }

        private void CompleteMovement()
        {
            transform.position = targetPosition;
            currentSpeed = 0f;
            if (state == CustomerState.WalkingToCounter)
            {
                state = CustomerState.WaitingAtCounter;
                SetVisualOpacity(1f);
                onArrivalCallback?.Invoke();
                onArrivalCallback = null;
            }
            else if (state == CustomerState.Leaving)
            {
                state = CustomerState.Inactive;
                departurePhase = DeparturePhase.None;
                SetVisualOpacity(0f);
                LeftShop?.Invoke(isHappy);
                onExitCallback?.Invoke();
                onExitCallback = null;
            }
        }
    }
}
