using UnityEngine;

namespace GreenShop
{
    /// <summary>
    /// Конфигурация жизненного цикла и параметров покупателей (Этап 3).
    /// Все временные интервалы, скорости и точки вынесены из логики в ScriptableObject.
    /// </summary>
    [CreateAssetMenu(fileName = "CustomerConfig", menuName = "GreenShop/Конфиг покупателей (CustomerConfig)")]
    public class CustomerConfig : ScriptableObject
    {
        [Header("Временные интервалы и волны (секунды)")]
        [Tooltip("Задержка появления самого первого покупателя после старта.")]
        [SerializeField, Min(0.5f)] private float firstCustomerDelay = 8f;

        [Tooltip("Количество покупателей в одной волне (приходят подряд без паузы).")]
        [SerializeField, Min(1)] private int waveSize = 3;

        [Tooltip("Пауза между покупателями внутри одной волны (0 = следующий идёт сразу после ухода предыдущего).")]
        [SerializeField, Min(0f)] private float intraWaveDelay = 0f;

        [Tooltip("Базовый перерыв после завершения волны из N покупателей.")]
        [SerializeField, Min(1f)] private float spawnInterval = 13.3f;

        [Tooltip("Включён ли таймер терпения покупателя (по MVP выключен — ждёт до обслуживания).")]
        [SerializeField] private bool patienceEnabled = false;

        [Tooltip("Время терпения покупателя у кассы при включённом таймере.")]
        [SerializeField, Min(3f)] private float patienceDuration = 25f;

        [Header("Движение")]
        [Tooltip("Скорость ходьбы покупателя (юнитов в секунду).")]
        [SerializeField, Min(0.5f)] private float moveSpeed = 2.5f;

        [Header("Внешность и анимация")]
        [Tooltip("Спрайты покупателей; подряд выбираются разные внешности, если их достаточно.")]
        [SerializeField] private Sprite[] looks = new Sprite[0];

        [Tooltip("Расстояние одного шага в мировых единицах.")]
        [SerializeField, Min(0.01f)] private float strideLength = 0.6f;

        [Tooltip("Высота шага в мировых единицах.")]
        [SerializeField, Min(0f)] private float bobHeight = 0.05f;

        [Tooltip("Максимальный угол покачивания корпуса при шаге.")]
        [SerializeField, Range(0f, 1f)] private float swayAngle = 0.4f;

        [Tooltip("Максимальный наклон корпуса в сторону движения.")]
        [SerializeField, Range(0f, 1f)] private float leanAngle = 0.6f;

        [Tooltip("Амплитуда дыхания как доля масштаба по Y.")]
        [SerializeField, Range(0f, 0.01f)] private float breathAmount = 0.0075f;

        [Tooltip("Частота дыхания в герцах.")]
        [SerializeField, Min(0f)] private float breathFrequency = 0.4f;

        [Tooltip("Слабый угол покачивания во время ожидания.")]
        [SerializeField, Range(0f, 1f)] private float restSwayAngle = 0.15f;

        [Tooltip("Длительность проявления у двери и растворения у выхода.")]
        [SerializeField, Min(0f)] private float fadeTime = 0.15f;

        [Tooltip("Высота радостного прыжка в мировых единицах.")]
        [SerializeField, Min(0f)] private float hopHeight = 0.1f;

        [Tooltip("Длительность одного радостного прыжка.")]
        [SerializeField, Min(0f)] private float hopDuration = 0.24f;

        [Tooltip("Длительность горизонтального разворота перед уходом (не более 0.15 с).")]
        [SerializeField, Range(0.01f, 0.15f)] private float flipDuration = 0.12f;

        [Tooltip("Время плавного разгона до скорости ходьбы.")]
        [SerializeField, Min(0f)] private float accelerationTime = 0.2f;

        [Tooltip("Время плавного торможения у цели.")]
        [SerializeField, Min(0f)] private float brakingTime = 0.35f;

        [Tooltip("Скорость, ниже которой фиксируется прибытие к точке.")]
        [SerializeField, Min(0f)] private float arrivalSpeedThreshold = 0.06f;

        [Header("Габариты и точки (пиксели 1920x1080 / мировые координаты)")]
        [Tooltip("Точка появления (у двери).")]
        [SerializeField] private Vector3 doorPoint = new Vector3(8.4f, -3.4f, 0f);

        [Tooltip("Точка ожидания у прилавка (между котом и звонком).")]
        [SerializeField] private Vector3 counterPoint = new Vector3(3.7f, -3.4f, 0f);

        [Tooltip("Точка ухода (через дверь).")]
        [SerializeField] private Vector3 exitPoint = new Vector3(8.4f, -3.4f, 0f);

        [Tooltip("Смещение пузыря заказа относительно центра покупателя.")]
        [SerializeField] private Vector3 bubbleOffset = new Vector3(0f, 2.3f, 0f);

        [Tooltip("Целевая высота персонажа в пикселях при 1920x1080.")]
        [SerializeField, Min(1f)] private float targetHeight = 559f;

        [Tooltip("Зазор между макушкой и нижним краем пузыря заказа в пикселях при 1920x1080.")]
        [SerializeField, Min(0f)] private float headGap = 15f;

        [Header("Модификаторы улучшений")]
        [Tooltip("Множитель интервала появления (улучшение «Приток покупателей» выставляет 0.5f).")]
        [SerializeField, Range(0.1f, 1f)] private float spawnIntervalMultiplier = 1f;

        private int previousLookIndex = -1;
        private int lastLookIndex = -1;

        public float FirstCustomerDelay => firstCustomerDelay;
        public int WaveSize => waveSize;
        public float IntraWaveDelay => intraWaveDelay;
        public float WaveCooldown => spawnInterval * spawnIntervalMultiplier;
        public float BaseWaveCooldown => spawnInterval;
        public float SpawnInterval => WaveCooldown;
        public float BaseSpawnInterval => BaseWaveCooldown;
        public bool PatienceEnabled => patienceEnabled;
        public float PatienceDuration => patienceDuration;
        public float MoveSpeed => moveSpeed;
        public float StrideLength => strideLength;
        public float BobHeight => bobHeight;
        public float SwayAngle => swayAngle;
        public float LeanAngle => leanAngle;
        public float BreathAmount => breathAmount;
        public float BreathFrequency => breathFrequency;
        public float RestSwayAngle => restSwayAngle;
        public float FadeTime => fadeTime;
        public float HopHeight => hopHeight;
        public float HopDuration => hopDuration;
        public float FlipDuration => flipDuration;
        public float AccelerationTime => accelerationTime;
        public float BrakingTime => brakingTime;
        public float ArrivalSpeedThreshold => arrivalSpeedThreshold;
        public Vector3 DoorPoint => doorPoint;
        public Vector3 CounterPoint => counterPoint;
        public Vector3 ExitPoint => exitPoint;
        public Vector3 BubbleOffset => bubbleOffset;
        public float TargetHeight => targetHeight;
        public float HeadGap => headGap;
        public float SpawnIntervalMultiplier => spawnIntervalMultiplier;

        public void SetSpawnIntervalMultiplier(float multiplier)
        {
            spawnIntervalMultiplier = Mathf.Clamp(multiplier, 0.1f, 1f);
        }

        public void SetPatienceEnabled(bool enabled)
        {
            patienceEnabled = enabled;
        }

        public Sprite GetNextLook()
        {
            if (looks == null || looks.Length == 0)
            {
                return null;
            }

            bool avoidPrevious = true;
            bool avoidLast = true;
            int candidates = CountLookCandidates(avoidPrevious, avoidLast);
            if (candidates == 0)
            {
                avoidPrevious = false;
                candidates = CountLookCandidates(avoidPrevious, avoidLast);
            }
            if (candidates == 0)
            {
                avoidLast = false;
                candidates = CountLookCandidates(avoidPrevious, avoidLast);
            }
            if (candidates == 0)
            {
                return null;
            }

            int choice = Random.Range(0, candidates);
            for (int i = 0; i < looks.Length; i++)
            {
                if (!IsLookCandidate(i, avoidPrevious, avoidLast))
                {
                    continue;
                }
                if (choice-- == 0)
                {
                    previousLookIndex = lastLookIndex;
                    lastLookIndex = i;
                    return looks[i];
                }
            }

            return null;
        }

        private int CountLookCandidates(bool avoidPrevious, bool avoidLast)
        {
            int count = 0;
            for (int i = 0; i < looks.Length; i++)
            {
                if (IsLookCandidate(i, avoidPrevious, avoidLast))
                {
                    count++;
                }
            }
            return count;
        }

        private bool IsLookCandidate(int index, bool avoidPrevious, bool avoidLast)
        {
            return looks[index] != null
                && (!avoidLast || index != lastLookIndex)
                && (!avoidPrevious || index != previousLookIndex);
        }

        private void OnEnable()
        {
            // Сбрасываем множитель в 1 при запуске сессии
            spawnIntervalMultiplier = 1f;
            previousLookIndex = -1;
            lastLookIndex = -1;
        }

        private void OnValidate()
        {
            firstCustomerDelay = Mathf.Max(0.5f, firstCustomerDelay);
            waveSize = Mathf.Max(1, waveSize);
            intraWaveDelay = Mathf.Max(0f, intraWaveDelay);
            spawnInterval = Mathf.Max(1f, spawnInterval);
            patienceDuration = Mathf.Max(3f, patienceDuration);
            moveSpeed = Mathf.Max(0.5f, moveSpeed);
            strideLength = Mathf.Max(0.01f, strideLength);
            bobHeight = Mathf.Max(0f, bobHeight);
            swayAngle = Mathf.Clamp(swayAngle, 0f, 1f);
            leanAngle = Mathf.Clamp(leanAngle, 0f, 1f);
            breathAmount = Mathf.Clamp(breathAmount, 0f, 0.01f);
            breathFrequency = Mathf.Max(0f, breathFrequency);
            restSwayAngle = Mathf.Clamp(restSwayAngle, 0f, 1f);
            fadeTime = Mathf.Max(0f, fadeTime);
            hopHeight = Mathf.Max(0f, hopHeight);
            hopDuration = Mathf.Max(0f, hopDuration);
            flipDuration = Mathf.Clamp(flipDuration, 0.01f, 0.15f);
            accelerationTime = Mathf.Max(0f, accelerationTime);
            brakingTime = Mathf.Max(0f, brakingTime);
            arrivalSpeedThreshold = Mathf.Max(0f, arrivalSpeedThreshold);
            targetHeight = Mathf.Max(1f, targetHeight);
            headGap = Mathf.Max(0f, headGap);
            spawnIntervalMultiplier = Mathf.Clamp(spawnIntervalMultiplier, 0.1f, 1f);
        }
    }
}
