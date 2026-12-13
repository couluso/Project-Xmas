using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Mowtow.Feel;
using Mowtow.Interaction;
using Mowtow.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Mowtow.Care
{
    /// <summary>
    /// Base des soins (mini-jeux diégétiques). En interagissant, la caméra glisse vers <see cref="viewPoint"/>,
    /// le joueur est figé et la souris devient un curseur pour manipuler les objets du poste.
    /// Clic droit / Échap : quitter. Hériter et implémenter <see cref="OnBegin"/> et <see cref="Tick"/>.
    /// </summary>
    public abstract class CareStation : Interactable
    {
        [Header("Soin")]
        [SerializeField] private string careName = "Soin";
        [SerializeField] protected Transform viewPoint;
        [SerializeField] protected CareHUD hud;
        [SerializeField] private float blendTime = 0.55f;
        [Tooltip("Légère rotation de la caméra vers le curseur (degrés).")]
        [SerializeField] private Vector2 cursorParallax = new Vector2(4f, 3f);
        [SerializeField] private LayerMask mouseMask = ~0;
        [Tooltip("Facultatif : lit qui regroupe plusieurs soins (c'est lui qui choisit le soin à faire).")]
        [SerializeField] private PatientCare patient;
        [Tooltip("Avec un lit : ce soin se lance en regardant le poste lui-même (bureau), pas la patiente.")]
        [SerializeField] private bool startAtStation;
        [Tooltip("Sans panneau de HUD (consigne, barre) : tout se lit dans la scène (ordonnance...).")]
        [SerializeField] private bool hideHudPanel;

        [Header("Sons")]
        [SerializeField] protected AudioSource sfx;
        [SerializeField] private AudioClip successClip;
        [SerializeField] private AudioClip failClip;
        [SerializeField] private AudioClip pickupClip;

        public event Action<CareStation> Completed;

        public string CareName => careName;
        public bool IsDone { get; private set; }

        /// <summary>Nombre de soins en cours (le téléphone ne se sort pas pendant un geste).</summary>
        public static int ActiveSessions { get; private set; }
        public bool InSession { get; private set; }

        protected Camera Cam { get; private set; }
        protected FovKick Fov { get; private set; }
        protected Mouse M => Mouse.current;
        protected bool Clicked => M != null && M.leftButton.wasPressedThisFrame;
        protected bool Held => M != null && M.leftButton.isPressed;
        protected bool Released => M != null && M.leftButton.wasReleasedThisFrame;
        // Crans de molette : selon la plateforme, un cran vaut ±120 ou ±1 (Input System récent)
        protected float Scroll
        {
            get
            {
                float y = M != null ? M.scroll.ReadValue().y : 0f;
                if (Mathf.Approximately(y, 0f)) return 0f;
                return Mathf.Clamp(Mathf.Abs(y) >= 60f ? y / 120f : Mathf.Sign(y) * Mathf.Max(1f, Mathf.Round(Mathf.Abs(y))), -3f, 3f);
            }
        }
        protected Vector2 MouseDelta => M != null ? M.delta.ReadValue() : Vector2.zero;

        private PlayerInteractor interactor;
        private PlayerInputHandler input;
        private FirstPersonController controller;
        private FirstPersonLook look;
        private Transform camT;
        private Collider[] hoverTargets = Array.Empty<Collider>();
        private Vector3 fromPos;
        private Quaternion fromRot;
        private float blend;
        private bool leaving;
        private bool locked;
        private Vector2 parallax;

        public PatientCare Patient => patient;
        public bool StartsAtStation => startAtStation;

        private bool OwnStart => patient == null || startAtStation;

        public override string Prompt => !OwnStart ? patient.Prompt : IsDone ? $"{careName} : fait" : promptText;

        public override bool CanInteract(PlayerInteractor who) =>
            !OwnStart ? patient.CanInteract(who)
                      : !IsDone && !InSession && (patient == null || patient.Next == this) && base.CanInteract(who);

        public override string Hint(PlayerInteractor who)
        {
            if (!OwnStart) return patient.Hint(who);
            if (patient == null || InSession) return null;
            if (IsDone) return $"{careName} : fait";
            if (!patient.Present) return null;
            if (!patient.Selected.Contains(this)) return $"Pas de {careName.ToLowerInvariant()} pour {patient.Label}";
            if (patient.Next != this && patient.NextCareName != null) return $"{careName} : après {patient.NextCareName.ToLowerInvariant()}";
            return null;
        }

        // Regarder n'importe quel objet du lit lance le soin suivant de la patiente (sauf un poste à part, comme le bureau)
        protected override void OnInteract(PlayerInteractor who)
        {
            if (!OwnStart) patient.Interact(who);
            else Begin(who);
        }

        /// <summary>Ouvre la session de soin (caméra sur le geste, curseur libre).</summary>
        public void Begin(PlayerInteractor who)
        {
            if (IsDone || InSession) return;
            interactor = who;
            camT = who.transform;
            Cam = who.GetComponent<Camera>();
            Fov = who.GetComponent<FovKick>();
            input = who.GetComponentInParent<PlayerInputHandler>();
            controller = who.GetComponentInParent<FirstPersonController>();
            look = who.GetComponentInParent<FirstPersonLook>();
            if (hud == null) hud = FindAnyObjectByType<CareHUD>();

            SetPlayerLocked(true);
            InSession = true;
            ActiveSessions++;
            leaving = false;
            locked = false;
            blend = 0f;
            fromPos = camT.position;
            fromRot = camT.rotation;
            if (hud != null) { hud.Open(careName); hud.SetPanelHidden(hideHudPanel); }
            Play(pickupClip, 0.6f);
            OnBegin();
        }

        private void SetPlayerLocked(bool value)
        {
            if (controller != null) controller.MovementLocked = value;
            if (look != null) look.LookLocked = value;
            if (interactor != null) interactor.Locked = value;
            if (input != null)
            {
                input.CursorFree = value;
                input.SetCursorLocked(!value);
            }
            Cursor.lockState = value ? CursorLockMode.Confined : CursorLockMode.Locked;
            Cursor.visible = false; // curseur dessiné par le CareHUD
        }

        private void Update()
        {
            if (!InSession) return;
            float dt = Time.unscaledDeltaTime;

            if (!leaving)
            {
                blend = Mathf.MoveTowards(blend, 1f, dt / blendTime);
                Vector2 n = MouseNormalized();
                parallax = Vector2.Lerp(parallax, n, 1f - Mathf.Exp(-4f * dt));
                float e = Smooth(blend);
                // Respiration de la soignante : la caméra ne reste jamais parfaitement immobile
                float t = Time.unscaledTime;
                Vector2 breath = new Vector2(Mathf.Sin(t * 1.1f) * 0.35f + Mathf.Sin(t * 0.37f) * 0.2f, Mathf.Sin(t * 0.8f + 1.3f) * 0.3f);
                Quaternion target = viewPoint.rotation * Quaternion.Euler(-parallax.y * cursorParallax.y + breath.y, parallax.x * cursorParallax.x + breath.x, 0f);
                Vector3 bob = viewPoint.up * (Mathf.Sin(t * 1.1f) * 0.0025f);
                camT.SetPositionAndRotation(Vector3.Lerp(fromPos, viewPoint.position + bob, e), Quaternion.Slerp(fromRot, target, e));

                if (hud != null)
                {
                    Collider hovered = HoverHit();
                    hud.SetCursor(M != null ? M.position.ReadValue() : Vector2.zero, hovered != null);
                    if (Clicked) hud.PunchCursor();
                    UpdateGlow(hovered, dt);
                }

                if (!locked && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Leave();
                else if (!locked && M != null && M.rightButton.wasPressedThisFrame) Leave();
                else if (blend > 0.6f) Tick(Time.deltaTime);
            }
            else
            {
                blend = Mathf.MoveTowards(blend, 0f, dt / (blendTime * 0.8f));
                Transform parent = camT.parent;
                float e = Smooth(blend);
                camT.SetPositionAndRotation(Vector3.Lerp(parent.position, fromPos, e), Quaternion.Slerp(parent.rotation, viewPoint.rotation, e));
                if (blend <= 0f)
                {
                    camT.localPosition = Vector3.zero;
                    camT.localRotation = Quaternion.identity;
                    InSession = false;
                    ActiveSessions = Mathf.Max(0, ActiveSessions - 1);
                    SetPlayerLocked(false);
                    if (Fov != null) Fov.ExternalOffset = 0f;
                }
            }
        }

        private void OnDisable()
        {
            if (InSession) ActiveSessions = Mathf.Max(0, ActiveSessions - 1);
            InSession = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => ActiveSessions = 0;

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        private Vector2 MouseNormalized()
        {
            if (M == null) return Vector2.zero;
            Vector2 p = M.position.ReadValue();
            // Borné : un curseur hors de la fenêtre ne doit pas faire pivoter la vue
            return Vector2.ClampMagnitude(new Vector2(p.x / Screen.width * 2f - 1f, p.y / Screen.height * 2f - 1f), 1.2f);
        }

        /// <summary>Change de point de vue pendant le soin : la caméra glisse jusqu'au nouveau repère.</summary>
        protected void MoveView(Transform view)
        {
            viewPoint = view;
            if (!InSession || camT == null) return;
            fromPos = camT.position;
            fromRot = camT.rotation;
            blend = 0f;
        }

        /// <summary>Quitte le poste (le soin reprendra de zéro).</summary>
        protected void Leave()
        {
            if (!InSession || leaving) return;
            leaving = true;
            fromPos = viewPoint.position;
            hoverTargets = Array.Empty<Collider>();
            ClearGlow();
            if (hud != null) hud.Close();
            OnEnd(IsDone);
        }

        // ------------------------------------------------------------------ Aides pour les soins

        private readonly RaycastHit[] rayHits = new RaycastHit[16];

        /// <summary>
        /// Rayon souris → monde (ignore les triggers et le corps de la joueuse : quand la caméra se retourne,
        /// vers le tableau blanc par exemple, sa capsule reste entre la caméra et l'objet visé).
        /// </summary>
        protected bool MouseRay(out RaycastHit hit)
        {
            hit = default;
            if (Cam == null || M == null) return false;
            Ray ray = Cam.ScreenPointToRay(M.position.ReadValue());
            int n = Physics.RaycastNonAlloc(ray, rayHits, 6f, mouseMask, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                var h = rayHits[i];
                if (h.distance >= best || h.collider is CharacterController || h.collider.GetComponentInParent<FirstPersonController>() != null) continue;
                best = h.distance;
                hit = h;
            }
            return best < float.PositiveInfinity;
        }

        protected bool MouseOver(Collider c) => c != null && MouseRay(out RaycastHit h) && h.collider == c;
        protected bool MouseOver(Collider c, out RaycastHit hit) => MouseRay(out hit) && hit.collider == c;

        /// <summary>Point sous la souris sur un plan (pour déplacer un objet tenu).</summary>
        protected bool MouseOnPlane(Vector3 point, Vector3 normal, out Vector3 world)
        {
            world = point;
            if (Cam == null || M == null) return false;
            Ray ray = Cam.ScreenPointToRay(M.position.ReadValue());
            var plane = new Plane(normal, point);
            if (!plane.Raycast(ray, out float d)) return false;
            world = ray.GetPoint(d);
            return true;
        }

        /// <summary>Colliders qui font grossir le curseur quand on les survole.</summary>
        protected void SetHover(params Collider[] targets)
        {
            hoverTargets = targets ?? Array.Empty<Collider>();
            RebuildGlow();
        }

        private Collider HoverHit()
        {
            if (hoverTargets.Length == 0 || !MouseRay(out RaycastHit h)) return null;
            return Array.IndexOf(hoverTargets, h.collider) >= 0 ? h.collider : null;
        }

        // ------------------------------------------------------------------ Surbrillance au survol

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        // Les objets à utiliser « respirent » doucement (on voit quoi cliquer), et s'illuminent franchement au survol
        private struct GlowItem { public Collider Col; public Renderer R; public Color Base; }
        private readonly List<GlowItem> glowItems = new List<GlowItem>();
        private Collider glowCollider;
        private float glow;
        private MaterialPropertyBlock glowBlock;

        /// <summary>Renderers à ne jamais éclaircir (couleur pilotée ailleurs).</summary>
        protected virtual bool CanGlow(Renderer r) => true;

        private void RebuildGlow()
        {
            ClearGlow();
            foreach (var col in hoverTargets)
            {
                if (col == null) continue;
                foreach (var r in col.GetComponentsInChildren<Renderer>())
                {
                    if (!CanGlow(r) || r.sharedMaterial == null || !r.sharedMaterial.HasProperty(BaseColorId)) continue;
                    if (glowItems.Exists(g => g.R == r)) continue;
                    glowItems.Add(new GlowItem { Col = col, R = r, Base = r.sharedMaterial.GetColor(BaseColorId) });
                }
            }
        }

        private void ClearGlow()
        {
            glowBlock ??= new MaterialPropertyBlock();
            foreach (var g in glowItems)
            {
                if (g.R == null) continue;
                g.R.GetPropertyBlock(glowBlock);
                glowBlock.SetColor(BaseColorId, g.Base);
                g.R.SetPropertyBlock(glowBlock);
            }
            glowItems.Clear();
            glowCollider = null;
            glow = 0f;
        }

        private void UpdateGlow(Collider hovered, float dt)
        {
            if (hovered != glowCollider) { glowCollider = hovered; glow = 0f; }
            glow = Mathf.MoveTowards(glow, hovered != null ? 1f : 0f, dt * 8f);
            float t = Time.unscaledTime;
            float idle = 0.35f + 0.4f * (0.5f + 0.5f * Mathf.Sin(t * 4f));
            float hot = glow * (1.3f + 0.2f * Mathf.Sin(t * 8f));
            glowBlock ??= new MaterialPropertyBlock();
            foreach (var g in glowItems)
            {
                if (g.R == null) continue;
                float k = g.Col == hovered ? Mathf.Max(idle, hot) : idle;
                g.R.GetPropertyBlock(glowBlock);
                Color c = g.Base * (1f + 0.8f * k) + new Color(0.32f, 0.4f, 0.35f) * k; // le terme ajouté éclaire aussi les objets sombres
                c.a = g.Base.a;
                glowBlock.SetColor(BaseColorId, c);
                g.R.SetPropertyBlock(glowBlock);
            }
        }

        /// <summary>Affiche "étape i / n" à côté du nom du soin.</summary>
        protected void Step(int index, int count) { if (hud != null) hud.SetStep(index, count); }

        protected void Instruction(string text) { if (hud != null) hud.SetInstruction(text); }
        protected void Progress(float value) { if (hud != null) hud.SetProgress(value); }
        protected void Gauge(float value, Vector2 good, float danger = 2f, string label = null) { if (hud != null) hud.SetGauge(value, good, danger, label); }
        protected void HideGauge() { if (hud != null) hud.HideGauge(); }

        protected void Play(AudioClip clip, float volume = 1f, float pitch = 1f, float pitchJitter = 0.05f)
        {
            if (sfx == null || clip == null) return;
            sfx.pitch = pitch * UnityEngine.Random.Range(1f - pitchJitter, 1f + pitchJitter);
            sfx.PlayOneShot(clip, volume);
        }

        protected void Fail(string message)
        {
            Play(failClip, 0.8f);
            CameraShaker.ShakeAll(0.22f);
            if (hud != null) hud.Fail(message);
        }

        /// <summary>Mot du tampon de réussite (par défaut "SOIN VALIDÉ").</summary>
        protected virtual string SuccessWord => null;

        /// <summary>Soin réussi : flash, tampon, puis retour au joueur.</summary>
        protected void Complete()
        {
            if (IsDone) return;
            IsDone = true;
            locked = true;
            SetHover();
            Play(successClip, 0.9f, 1f, 0f);
            CameraShaker.ShakeAll(0.08f);
            if (Fov != null) Fov.Punch(-12f);
            if (hud != null) hud.Success(SuccessWord);
            Completed?.Invoke(this);
            StartCoroutine(LeaveAfter(1.6f));
        }

        private IEnumerator LeaveAfter(float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            Leave();
        }

        /// <summary>Poste réutilisable (accueil) : redevient faisable une fois la session finie.</summary>
        protected void ResetDone()
        {
            IsDone = false;
            locked = false;
        }

        /// <summary>Empêche de quitter (pendant une action en cours).</summary>
        protected void LockExit(bool value) => locked = value;

        /// <summary>Déplace un objet en arc (local au parent actuel), avec une petite rotation.</summary>
        protected IEnumerator Fly(Transform t, Vector3 worldPos, Quaternion worldRot, float duration, float arc = 0.08f)
        {
            Vector3 p0 = t.position;
            Quaternion r0 = t.rotation;
            for (float k = 0f; k < 1f; k += Time.deltaTime / duration)
            {
                float e = Smooth(k);
                t.SetPositionAndRotation(Vector3.Lerp(p0, worldPos, e) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * arc), Quaternion.Slerp(r0, worldRot, e));
                yield return null;
            }
            t.SetPositionAndRotation(worldPos, worldRot);
        }

        /// <summary>Remet le soin à zéro (abandon) — à implémenter par chaque poste.</summary>
        protected virtual void OnEnd(bool success) { }
        protected abstract void OnBegin();
        protected abstract void Tick(float dt);
    }
}
