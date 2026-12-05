using System;
using UnityEngine;

namespace AmberLeaf
{
    public sealed class GuildStation : MonoBehaviour
    {
        public enum Kind { Journal, Bell, Affinity = 4, Survey, Forms, Application, Registry, RequestShelf, MissionBoard, IncomingRequests = 12, PresentedCard, LoosePaper }
        public const int Layer = 28;
        public Kind station;
        public Renderer topSheet;
        internal GuildRank? registerTab;
        private Renderer[] focusRenderers;

        internal Renderer[] FocusRenderers => focusRenderers ??= FindFocusRenderers();

        private Renderer[] FindFocusRenderers()
        {
            if (topSheet) return new[] { topSheet };
            if (station == Kind.Journal || station == Kind.Bell)
            {
                // The journal and bell share the same Blender model with the inkwell and lantern.
                Bounds area = GetComponent<BoxCollider>().bounds;
                area.Expand(new Vector3(.12f,.12f,.12f));
                var props = transform.parent.Find("Предметы на стойке · Blender");
                return props ? Array.FindAll<MeshRenderer>(props.GetComponentsInChildren<MeshRenderer>(),
                    part => area.Contains(part.bounds.center)) : Array.Empty<Renderer>();
            }
            Transform model = station == Kind.MissionBoard ? transform.GetChild(0) : transform;
            return Array.FindAll(model.GetComponentsInChildren<Renderer>(station is Kind.RequestShelf or Kind.IncomingRequests),
                part => !part.GetComponent<TextMesh>());
        }
    }

    public sealed partial class GuildDesk
    {
        private Vector3 standingEye;
        private GuildStation readingStation;

        private GuildStation StationAtRay(Ray ray,out RaycastHit hit)
        {
            int layers = 1 << GuildStation.Layer;
            if (CardOnCounter && identity && identity.gameObject.activeSelf)
            {
                identity.SyncForPicking();
                layers |= 1 << GuildIdentityModel.HitLayer;
            }
            if (Physics.Raycast(ray, out hit, 3.4f, layers, QueryTriggerInteraction.Collide))
                return hit.collider.GetComponent<GuildStation>();
            return missionOffice != null && missionOffice.boardTarget.Raycast(ray, out hit, RequestReach)
                ? missionOffice.boardStation : null;
        }

        private GuildStation PointedStation(out RaycastHit hit) =>
            StationAtRay(view.ViewportPointToRay(new Vector3(.5f,.5f)),out hit);

        private bool CanUseStation(GuildStation target) => target && (target.station switch
        {
            GuildStation.Kind.Forms => CanTakeBlank,
            GuildStation.Kind.RequestShelf => ShelfHasRequests,
            GuildStation.Kind.IncomingRequests => RequestStackCount > 0,
            GuildStation.Kind.PresentedCard => CardOnCounter,
            _ => true
        });

        private string StationPrompt(GuildStation target) => target.station switch
        {
            GuildStation.Kind.Forms => PaperInUse ? "Бланк уже на столе" : "ЛКМ · Взять бланк  ("+ paperStock +")",
            GuildStation.Kind.Application => "ЛКМ · Приблизиться к заявлению",
            GuildStation.Kind.Affinity => "ЛКМ · Сфера стихий",
            GuildStation.Kind.Survey => "ЛКМ · Шестигранник",
            GuildStation.Kind.Registry => target.registerTab.HasValue ? "ЛКМ · Открыть ранг "+target.registerTab.Value : "ЛКМ · Книга учёта",
            GuildStation.Kind.Journal => "ЛКМ · Журнал",
            GuildStation.Kind.RequestShelf => ShelfHasRequests ? "ЛКМ · Взять отложенные заявки" : "Полка для заявок пуста",
            GuildStation.Kind.IncomingRequests => "E / ЛКМ · Взять верхнюю заявку  (" + RequestStackCount + ")",
            GuildStation.Kind.LoosePaper => "E / ЛКМ · Взять бумажный комок",
            GuildStation.Kind.PresentedCard => "E / ЛКМ · Взять удостоверение",
            GuildStation.Kind.MissionBoard => "E / ЛКМ · Доска поручений",
            _ => CanCallNext ? "ЛКМ · Вызвать звонком" : "ЛКМ · Позвонить"
        };

        private void UseStation(GuildStation station, Vector3 contact)
        {
            switch (station.station)
            {
                case GuildStation.Kind.Forms:
                    TouchStock(station,contact);
                    break;
                case GuildStation.Kind.Application:
                    if (correctingCard.HasValue) SetPanel(Panel.Application);
                    else if (signatureConfirmed && IsNewApplicant && !approvedApplications.ContainsKey(visitors[activeVisitor].actor))
                        BeginApplication(visitors[activeVisitor]);
                    else SetPanel(Panel.ObjectView,station);
                    break;
                case GuildStation.Kind.Affinity:
                case GuildStation.Kind.Survey:
                    bool orb=station.station==GuildStation.Kind.Affinity;
                    if (CanReadIntakeInstrument(orb))
                        ReadIntakeInstrument(orb);
                    else SetPanel(Panel.ObjectView,station);
                    break;
                case GuildStation.Kind.Registry:
                    TurnToRegister(Panel.Registry,registryPoint.GetComponent<GuildStation>());
                    if (station.registerTab.HasValue) PressRegisterTab(station.registerTab.Value);
                    break;
                case GuildStation.Kind.LoosePaper: PickUpLoosePaper(station); break;
                case GuildStation.Kind.PresentedCard: InspectPresentedCard(); break;
                case GuildStation.Kind.Journal:
                    ViewLedgerDay(dayNumber);
                    journalShowsExperience = false;
                    SetPanel(Panel.Journal, station);
                    break;
                case GuildStation.Kind.RequestShelf: OpenRequestShelf(); break;
                case GuildStation.Kind.IncomingRequests:
                    OpenIncomingRequests();
                    LiftRequest();
                    break;
                case GuildStation.Kind.MissionBoard: OpenRequestBoard(); break;
                case GuildStation.Kind.Bell:
                    if (CanCallNext) RingForNextVisit();
                    else PlayDeskSound(DeskCue.DeskBell, .43f);
                    break;
            }
        }

        private void ClickAdjacentInstrumentOrSheet(GuildStation.Kind current)
        {
            var e = Event.current;
            if (e.type!=EventType.MouseDown || e.button!=0) return;
            var station = StationAtRay(view.ViewportPointToRay(PointerViewport(paperPointer)),out var hit);
            if (!station || station.station==current) return;
            if (station.station!=GuildStation.Kind.Application && station.station!=GuildStation.Kind.Affinity &&
                station.station!=GuildStation.Kind.Survey) return;
            e.Use();
            UseStation(station,hit.point);
        }

        private void PoseReadingStation(float dt)
        {
            Vector3 target = readingStation.GetComponent<BoxCollider>().bounds.center;
            Vector3 towardPlayer = Vector3.ProjectOnPlane(view.transform.parent.TransformPoint(standingEye)-target,Vector3.up).normalized;
            bool orb = readingStation.station==GuildStation.Kind.Affinity;
            Vector3 offset = Vector3.up*(orb ? .25f : .55f) + towardPlayer*(orb ? .48f : .30f);
            float blend = 1-Mathf.Exp(-dt*7);
            view.transform.SetPositionAndRotation(Vector3.Lerp(view.transform.position,target+offset,blend),
                Quaternion.Slerp(view.transform.rotation,Quaternion.LookRotation(-offset,Vector3.up),blend));
        }
    }
}
