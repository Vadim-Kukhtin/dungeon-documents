using UnityEngine;

namespace AmberLeaf
{
    public enum DayPeriod { Morning, Day, Evening }

    public sealed class GuildDaylight : MonoBehaviour
    {
        private const float DayStart = 14f;
        private const float EveningStart = 29f;
        private const float EveningEnd = 41f;
        private const float TransitionRadius = 2.4f;
        private const float LightingInterval = 1f / 15f;

        private static readonly int SurfaceColor = Shader.PropertyToID("_Color");
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        private struct Lighting
        {
            public Vector2 SunAngle;
            public Color Sun, Bounce, SkyAmbient, MidAmbient, FloorAmbient;
            public Color HoneyWindow, BlueWindow, CourtyardSky, WindowLight, PaperTint;
            public float SunPower, BouncePower, DaylightPower, LampPower, LampGlow;
        }

        private static readonly Lighting Morning = new Lighting
        {
            SunAngle = new Vector2(33, 155), Sun = Shade(0xFFF0CE), Bounce = Shade(0xB4C9EA),
            SkyAmbient = Shade(0xB79F95), MidAmbient = Shade(0xA27D73), FloorAmbient = Shade(0x765342),
            HoneyWindow = Shade(0xC2C19A), BlueWindow = Shade(0x87A6A1), CourtyardSky = Shade(0x90AA9B),
            WindowLight = Shade(0xDDE4BF), PaperTint = Shade(0xFFFCF4),
            SunPower = 1.12f, BouncePower = .56f, DaylightPower = 1f, LampPower = 1f, LampGlow = .90f
        };

        private static readonly Lighting Day = new Lighting
        {
            SunAngle = new Vector2(53, 183), Sun = Shade(0xFFF6E6), Bounce = Shade(0xCDDFFF),
            SkyAmbient = Shade(0xC5C5CC), MidAmbient = Shade(0x9FA6B2), FloorAmbient = Shade(0x797789),
            HoneyWindow = Shade(0xE2E7D3), BlueWindow = Shade(0xA6C8D8), CourtyardSky = Shade(0x98C4DC),
            WindowLight = Shade(0xDEEBFF), PaperTint = Color.white,
            SunPower = 1.43f, BouncePower = .63f, DaylightPower = 1.3f, LampPower = .46f, LampGlow = .35f
        };

        private static readonly Lighting Evening = new Lighting
        {
            SunAngle = new Vector2(18, 223), Sun = Shade(0xFFC28B), Bounce = Shade(0xA1ADD9),
            SkyAmbient = Shade(0x777592), MidAmbient = Shade(0x625670), FloorAmbient = Shade(0x554353),
            HoneyWindow = Shade(0x7F8EB3), BlueWindow = Shade(0x657AA1), CourtyardSky = Shade(0x687CA9),
            WindowLight = Shade(0x8CA8EA), PaperTint = Shade(0xEAD1C5),
            SunPower = .43f, BouncePower = .30f, DaylightPower = .43f, LampPower = 2.25f, LampGlow = 1.40f
        };

        [SerializeField] private Light sun;
        [SerializeField] private Light bounce;
        [SerializeField] private Light[] windowLights;
        [SerializeField] private Light[] roomLights;
        [SerializeField] private Renderer[] honeyPanes;
        [SerializeField] private Renderer[] bluePanes;
        [SerializeField] private Renderer courtyardSky;
        [SerializeField] private Material lampGlass;

        private MaterialPropertyBlock propertyBlock;
        private float[] windowPowers;
        private float[] roomPowers;
        private Color originalLampGlow;
        private float elapsed;
        private float nextLightingSample;
        private float appliedDay = -1;
        private float appliedEvening = -1;
        private int clockMinutes = -1;
        private string clockText;

        public Color PaperTint { get; private set; } = Color.white;
        internal float Elapsed => elapsed;
        public DayPeriod Period => elapsed < DayStart ? DayPeriod.Morning
            : elapsed < EveningStart ? DayPeriod.Day : DayPeriod.Evening;

        internal int CurrentMinutes
        {
            get { _ = ClockTime; return clockMinutes; }
        }

        public string ClockTime
        {
            get
            {
                DayPeriod period = Period;
                float minutes = period switch
                {
                    DayPeriod.Morning => Mathf.Lerp(480f, 720f, elapsed / DayStart),
                    DayPeriod.Day => Mathf.Lerp(720f, 1080f, Mathf.InverseLerp(DayStart, EveningStart, elapsed)),
                    _ => Mathf.Lerp(1080f, 1200f, Mathf.InverseLerp(EveningStart, EveningEnd, elapsed))
                };
                int rounded = Mathf.FloorToInt(minutes / 5) * 5;
                if (clockMinutes != rounded)
                {
                    clockMinutes = rounded;
                    clockText = $"{rounded / 60:00}:{rounded % 60:00}";
                }
                return clockText;
            }
        }

        public static string PeriodName(DayPeriod period) => period switch
        {
            DayPeriod.Morning => "Утро",
            DayPeriod.Day => "День",
            _ => "Вечер"
        };

        public void Configure(Light sunSource, Light bounceSource, Light[] exterior, Light[] lamps,
            Renderer[] honeyGlass, Renderer[] tintedGlass, Renderer sky, Material lampMaterial)
        {
            sun = sunSource;
            bounce = bounceSource;
            windowLights = exterior;
            roomLights = lamps;
            honeyPanes = honeyGlass;
            bluePanes = tintedGlass;
            courtyardSky = sky;
            lampGlass = lampMaterial;
        }

        private void Awake()
        {
            sun.cullingMask &= ~(1 << GuildEvidenceTable.Layer);
            bounce.cullingMask &= ~(1 << GuildEvidenceTable.Layer);
            propertyBlock = new MaterialPropertyBlock();
            windowPowers = ReadPowers(windowLights);
            roomPowers = ReadPowers(roomLights);
            originalLampGlow = lampGlass.GetColor(EmissionColor);
            RestartDay();
        }

        internal void AdvanceClock(float deltaTime)
        {
            if (elapsed >= EveningEnd) return;
            elapsed = Mathf.Min(elapsed + deltaTime, EveningEnd);
            if (elapsed >= nextLightingSample || elapsed == EveningEnd) SetLighting();
        }

        internal void AdvanceVisitorInterval() => WaitUntilMinute(Mathf.Min(CurrentMinutes + 5, 1200));

        internal void WaitUntilMinute(int minute)
        {
            if (minute <= CurrentMinutes) return;
            float time = minute <= 720 ? DayStart * Mathf.InverseLerp(480, 720, minute) :
                minute <= 1080 ? Mathf.Lerp(DayStart, EveningStart, Mathf.InverseLerp(720, 1080, minute)) :
                Mathf.Lerp(EveningStart, EveningEnd, Mathf.InverseLerp(1080, 1200, minute));
            // Place the clock inside the displayed five-minute tick despite float rounding at its boundary.
            RestoreClock(time + .0001f);
        }

        public void WaitUntil(DayPeriod period)
        {
            if (period <= Period) return;
            elapsed = period == DayPeriod.Day ? DayStart : EveningStart;
            SetLighting();
        }

        public void RestartDay() => RestoreClock(0);

        internal void RestoreClock(float time)
        {
            elapsed = Mathf.Clamp(time, 0, EveningEnd);
            SetLighting();
        }

        private void OnDestroy()
        {
            lampGlass.SetColor(EmissionColor, originalLampGlow);
        }

        private static float[] ReadPowers(Light[] lights)
        {
            var powers = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++)
                powers[i] = lights[i].intensity;
            return powers;
        }

        private void SetLighting()
        {
            nextLightingSample = elapsed + LightingInterval;
            float daytime = Transition(DayStart);
            float evening = Transition(EveningStart);
            if (daytime == appliedDay && evening == appliedEvening) return;
            appliedDay = daytime;
            appliedEvening = evening;
            if (evening > 0)
                Apply(Day, Evening, evening);
            else
                Apply(Morning, Day, daytime);
        }

        private float Transition(float boundary)
        {
            return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(boundary - TransitionRadius, boundary + TransitionRadius, elapsed));
        }

        private void Apply(Lighting from, Lighting to, float blend)
        {
            Vector2 angles = Vector2.Lerp(from.SunAngle, to.SunAngle, blend);
            sun.transform.localRotation = Quaternion.Euler(angles.x, angles.y, 0);
            sun.intensity = Mathf.Lerp(from.SunPower, to.SunPower, blend);
            sun.color = Color.Lerp(from.Sun, to.Sun, blend);
            bounce.intensity = Mathf.Lerp(from.BouncePower, to.BouncePower, blend);
            bounce.color = Color.Lerp(from.Bounce, to.Bounce, blend);
            RenderSettings.ambientSkyColor = Color.Lerp(from.SkyAmbient, to.SkyAmbient, blend);
            RenderSettings.ambientEquatorColor = Color.Lerp(from.MidAmbient, to.MidAmbient, blend);
            RenderSettings.ambientGroundColor = Color.Lerp(from.FloorAmbient, to.FloorAmbient, blend);
            PaperTint = Color.Lerp(from.PaperTint, to.PaperTint, blend);

            float outsidePower = Mathf.Lerp(from.DaylightPower, to.DaylightPower, blend);
            Color windowTint = Color.Lerp(from.WindowLight, to.WindowLight, blend);
            for (int i = 0; i < windowLights.Length; i++)
            {
                windowLights[i].color = windowTint;
                windowLights[i].intensity = windowPowers[i] * outsidePower;
            }
            float lampPower = Mathf.Lerp(from.LampPower, to.LampPower, blend);
            for (int i = 0; i < roomLights.Length; i++)
                roomLights[i].intensity = roomPowers[i] * lampPower;
            lampGlass.SetColor(EmissionColor, originalLampGlow * Mathf.Lerp(from.LampGlow, to.LampGlow, blend));

            Color honey = Color.Lerp(from.HoneyWindow, to.HoneyWindow, blend);
            Color blue = Color.Lerp(from.BlueWindow, to.BlueWindow, blend);
            foreach (Renderer pane in honeyPanes) TintGlass(pane, honey, .30f);
            foreach (Renderer pane in bluePanes) TintGlass(pane, blue, .32f);
            TintGlass(courtyardSky, Color.Lerp(from.CourtyardSky, to.CourtyardSky, blend), .39f);
        }

        private void TintGlass(Renderer pane, Color color, float emission)
        {
            propertyBlock.SetColor(SurfaceColor, color);
            propertyBlock.SetColor(EmissionColor, color.linear * emission);
            pane.SetPropertyBlock(propertyBlock);
        }

        private static Color Shade(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
    }
}
