using UnityEngine;

namespace AmberLeaf
{
    public sealed class GuildActor : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer artwork;
        [SerializeField] private Transform shadow;
        [SerializeField] private float height = 2.1f;
        [SerializeField] private float phase;
        [SerializeField] private bool hovers;
        [SerializeField] private AdventurerProfile profile;

        private GuildMouth mouth;
        private GuildBlink blink;
        private Sprite front, back;
        private Material faceMaterial;
        private bool animateFeet;
        private float turn, stride, previousPoseTime;
        private Vector3 expression;
        private Vector3 followOffset;
        private Renderer[] focusRenderers;
        internal GuildSlime Slime { get; private set; }
        internal int RankExperience { get; set; }
        internal int CareerExperience { get; set; } = -1;
        internal int TrainingPoints { get; set; }
        internal int MissionEarnings { get; set; }

        private void Awake() => Slime = GetComponent<GuildSlime>();

        private void EnsureArtwork()
        {
            if (!Application.isPlaying || artwork == null || front != null) return;
            front = artwork.sprite;
            back = Resources.Load<Sprite>("Guild/Backs/" + front.name);
            mouth = GuildMouth.Create(artwork);
            if (mouth != null) faceMaterial = artwork.sharedMaterial;
            animateFeet = front.name is "PartyBarbarian" or "PartyMage" or "Veyra" or "Nyxa" or "Aldric" or "RenarVelt";
            blink = GuildBlink.Create(artwork);
        }

        private void OnEnable()
        {
            EnsureArtwork();
            if (front == null) return;
            artwork.sprite = front;
            if (faceMaterial != null)
            {
                faceMaterial.SetFloat("_RearView", 0);
                faceMaterial.SetFloat("_FootPhase", 0);
            }
            artwork.flipX = false;
            expression = Vector3.zero;
            turn = 0;
            followOffset = Vector3.zero;
            stride = phase * .87f;
            previousPoseTime = Time.time;
            blink?.Restart(Time.time);
        }

        private void OnDisable() => mouth?.SetOpening(0);
        private void OnDestroy() => mouth?.Dispose();

        internal void SetMouthOpening(float value)
        {
            if (value > 0) EnsureArtwork();
            mouth?.SetOpening(value);
        }

        internal void SetExpression(Vector3 target, int poseStyle = 1)
        {
            expression = Vector3.Lerp(expression, target, 1 - Mathf.Exp(-Time.deltaTime * 8));
            if (faceMaterial != null)
                faceMaterial.SetVector("_Expression", new Vector4(expression.x, expression.y, expression.z, poseStyle));
        }

        public float Height => height;
        // Bob's eyes are painted at the eye coordinates used by the slime shader.
        internal Vector3 FaceTarget => Slime ? ArtworkPoint(.4765f, .551f) : transform.position + Vector3.up * (height * .71f);
        internal Vector3 SlimeMouth => ArtworkPoint(.477f, .49f) - artwork.transform.forward * .02f;
        internal Vector3 CardHandoffPoint => Slime
            ? ArtworkPoint(.48f, .30f) - artwork.transform.forward * .14f
            : transform.position + new Vector3(-.13f, 1.20f, .20f);

        private Vector3 ArtworkPoint(float u, float v)
        {
            Bounds bounds = artwork.sprite.bounds;
            return artwork.transform.TransformPoint(new Vector3(
                Mathf.Lerp(bounds.min.x, bounds.max.x, u), Mathf.Lerp(bounds.min.y, bounds.max.y, v), 0));
        }

        internal bool IntersectsGaze(Ray ray)
        {
            if (Slime) return Slime.HitArtwork(artwork, ray);
            var bounds = new Bounds(transform.position + Vector3.up * (height * .5f),
                new Vector3(height * .66f, height, .3f));
            return bounds.IntersectRay(ray);
        }

        public bool Hovers => hovers;
        public AdventurerProfile Profile => profile;
        private string displayName;
        internal string DisplayName { get => displayName ?? profile.name; set => displayName = value; }
        public Sprite Portrait => front != null ? front : artwork.sprite;
        internal Renderer[] FocusRenderers => focusRenderers ??= new Renderer[] { artwork };

        public void SetProfile(AdventurerProfile value) => profile = value;

        public void SetOpacity(float alpha)
        {
            Color color = artwork.color;
            color.a = alpha;
            artwork.color = color;
            if (Slime) Slime.TintCap(color);
            shadow.gameObject.SetActive(!hovers && alpha > .75f);
        }

        public void SetTint(Color tint)
        {
            tint.a = artwork.color.a;
            artwork.color = tint;
            if (Slime) Slime.TintCap(tint);
        }

        public void SetArtwork(SpriteRenderer renderer, Transform contactShadow, float actorHeight, float idlePhase, bool canHover)
        {
            artwork = renderer;
            shadow = contactShadow;
            height = actorHeight;
            phase = idlePhase;
            hovers = canHover;
            if (hovers) shadow.gameObject.SetActive(false);
        }

        internal Vector3 FollowOffset(Vector3 velocity, float deltaTime)
        {
            // Companions trail the leader by a fraction of a step and settle beside her at the counter.
            Vector3 target = -Vector3.ClampMagnitude(transform.parent.InverseTransformDirection(velocity), 3f)
                * (hovers ? .055f : .10f);
            followOffset = Vector3.Lerp(followOffset, target, 1 - Mathf.Exp(-deltaTime * (hovers ? 6 : 9)));
            return followOffset;
        }

        public void Pose(Camera camera, Vector3 velocity, float time, bool departing = false, int day = 0)
        {
            EnsureArtwork();
            float dt = Mathf.Clamp(time - previousPoseTime, 0f, .15f);
            previousPoseTime = time;
            if (back != null)
            {
                turn = Mathf.MoveTowards(turn, departing ? 1 : 0, dt / .30f);
                bool rear = turn >= .5f;
                Sprite poseSprite = rear ? back : front;
                if (artwork.sprite != poseSprite)
                {
                    artwork.sprite = poseSprite;
                    if (faceMaterial != null) faceMaterial.SetFloat("_RearView", rear ? 1 : 0);
                }
            }
            blink?.Update(time);
            float speed = velocity.magnitude;
            float lateral = Vector3.Dot(camera.transform.right, velocity);
            if (turn == 0 && !departing && Mathf.Abs(lateral) > 0.15f)
                artwork.flipX = lateral < 0;

            float swing = Mathf.Clamp01(speed / 3f);
            float cadence = 3.06f + .16f * phase;
            stride = Mathf.Repeat(stride + speed * dt * cadence, 2 * Mathf.PI);
            if (animateFeet && faceMaterial != null) faceMaterial.SetFloat("_FootPhase", Mathf.Sin(stride) * swing);
            float breath = Mathf.Sin(time * 2.4f + phase) * 0.012f;
            float scale = height / artwork.sprite.bounds.size.y;
            float step = Mathf.Abs(Mathf.Sin(stride)) * (.049f + .009f * Mathf.Repeat(phase, 3f)) * swing;
            float drift = time * 3.7f + phase;
            float lift = hovers ? Mathf.Sin(drift) * .063f : .022f + step;
            float sideSway = hovers ? Mathf.Cos(drift * .73f) * .035f : Mathf.Cos(stride) * .018f * swing;
            float tilt = hovers ? Mathf.Cos(drift) * 5f : Mathf.Sin(stride) * 2.7f * swing;

            artwork.transform.localPosition = new Vector3(sideSway, lift, 0f);
            Vector3 facing = transform.position - camera.transform.position;
            facing.y = 0;
            float yaw = 180f * (turn < .5f ? turn : turn - 1f);
            artwork.transform.rotation = Quaternion.LookRotation(facing) * Quaternion.Euler(0, yaw, tilt);
            artwork.transform.localScale = new Vector3(scale, scale * (1 + breath), scale);
            if (Slime)
            {
                Slime.Pose(artwork, time, dt, !Slime.InMotion, day);
                shadow.localScale = new Vector3(.51f,.26f,1);
            }
            else shadow.localScale = new Vector3(0.90f - step, 0.54f - step, 1);
        }
    }
}
