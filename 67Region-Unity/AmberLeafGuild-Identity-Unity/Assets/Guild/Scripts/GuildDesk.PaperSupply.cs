using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private GuildStation upperStock, touchedStock;
        private Renderer[] displayedPaper;
        private Vector3 paperStackBase;
        private GuildCounterQuill deskQuill;
        private Vector3 touchPoint;
        private float touchStarted;
        private bool returningFromDesk;
        private const float TouchContact = .14f, TouchEnd = .32f;
        private bool PaperInUse => applicationPage != null && applicationPage.sheet.gameObject.activeSelf;
        private bool CanTakeBlank => paperStock > 0 && !touchedStock && !PaperInUse && !guildClosed
            && (!applicant || !approvedApplications.ContainsKey(applicant));

        private void FindPaperSupply()
        {
            foreach (var station in FindObjectsByType<GuildStation>(FindObjectsSortMode.None))
                if (station.station == GuildStation.Kind.Forms && station.topSheet &&
                    (!upperStock || station.transform.position.y > upperStock.transform.position.y)) upperStock = station;
            if (upperStock)
            {
                deskQuill = upperStock.GetComponentInParent<GuildCounterQuill>();
                Renderer top = upperStock.topSheet;
                foreach (var part in top.transform.parent.GetComponentsInChildren<MeshRenderer>())
                    if (part.name == "LowerTop" || part.name.StartsWith("Gathering", System.StringComparison.Ordinal))
                        part.enabled = false;
                foreach (var station in FindObjectsByType<GuildStation>(FindObjectsSortMode.None))
                    if (station.station == GuildStation.Kind.Forms && station != upperStock)
                        station.GetComponent<BoxCollider>().enabled = false;
                displayedPaper = new Renderer[MaxPaperStock];
                displayedPaper[0] = top;
                for (int i = 1; i < displayedPaper.Length; i++)
                {
                    var leaf = Instantiate(top.gameObject, top.transform.parent);
                    leaf.name = "Бланк для заявления";
                    displayedPaper[i] = leaf.GetComponent<Renderer>();
                }
                paperStackBase = top.transform.position - Vector3.up * .056f;
                RefreshPaperStack();
            }
            var book = registryPoint.gameObject;
            book.layer = GuildStation.Layer;
            var hit = book.AddComponent<BoxCollider>();
            hit.isTrigger = true;
            // Keep the book trigger below the dividers so a ray can select their visible faces.
            hit.center = Vector3.up * .025f;
            hit.size = new Vector3(.495f,.05f,.57f);
            book.AddComponent<GuildStation>().station = GuildStation.Kind.Registry;
        }

        private void RefreshPaperStack()
        {
            if (displayedPaper == null) return;
            int count = Mathf.Clamp(paperStock, 0, displayedPaper.Length);
            for (int i = 0; i < displayedPaper.Length; i++)
            {
                var leaf = displayedPaper[i];
                int level = i == 0 ? Mathf.Max(0,count - 1) : i - 1;
                leaf.transform.position = paperStackBase + Vector3.up * (.007f * level);
                leaf.enabled = i < count;
            }
            upperStock.transform.position = displayedPaper[0].transform.position;
            upperStock.GetComponent<BoxCollider>().enabled = count > 0;
        }

        private void TouchStock(GuildStation stock, Vector3 point)
        {
            if (!CanTakeBlank || stock != upperStock) return;
            if (IsNewApplicant && !approvedApplications.ContainsKey(visitors[activeVisitor].actor))
                PrepareIntake(visitors[activeVisitor]);
            touchedStock = stock;
            touchPoint = point;
            touchStarted = Time.time;
        }

        private void UpdateStockTouch()
        {
            if (!touchedStock) return;
            float time = Time.time - touchStarted;
            if (time >= TouchContact && !PaperInUse)
            {
                intake ??= new GuildIntakeForm();
                paperStock--;
                RefreshPaperStack();
                applicationPage ??= new GuildApplicationParchment(guestSpot);
                applicationPage.sheet.gameObject.SetActive(true);
                PlayPaperLift();
            }
            if (time >= TouchEnd) touchedStock = null;
        }

        private float TouchReach()
        {
            if (!touchedStock) return 0;
            float time = Time.time - touchStarted;
            return Mathf.SmoothStep(0,1,time < TouchContact ? time / TouchContact :
                Mathf.InverseLerp(TouchEnd,TouchContact + .035f,time));
        }

        private void ClearDeskPaper()
        {
            touchedStock = null;
            if (deskQuill) deskQuill.ShowInWell(true);
            if (applicationPage != null) applicationPage.sheet.gameObject.SetActive(false);
        }

        private void AimFromStanding(Vector3 target)
        {
            Vector3 offset = view.transform.parent.InverseTransformDirection(target - view.transform.parent.TransformPoint(standingEye));
            float yaw = Mathf.Atan2(-offset.x,-offset.z)*Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(-offset.y,new Vector2(offset.x,offset.z).magnitude)*Mathf.Rad2Deg;
            look = new Vector2(Mathf.Clamp(yaw,-82,84),Mathf.Clamp(pitch-forwardView.eulerAngles.x,-19,68));
        }

        private void StandAtWorktop()
        {
            bool attending = correctingCard.HasValue || IsNewApplicant && !approvedApplications.ContainsKey(visitors[activeVisitor].actor);
            SetPanel(attending ? Panel.PaperSupply : Panel.None);
            Vector3 paper = guestSpot.TransformPoint(GuildApplicationParchment.CounterPosition);
            AimFromStanding(PaperInUse ? paper : Vector3.Lerp(upperStock.transform.position,paper,.30f));
        }

        private void DrawPaperSupply(float width,float height)
        {
            DrawSleeves(width,height);
            var station = PointedStation(out _);
            string action = station ? StationPrompt(station) : AtCounter && LookingAtGuest() ? "ЛКМ · К разговору" :
                PaperInUse ? "Наведите взгляд на предмет" : paperStock > 0 ? "Посмотрите на стопку бланков" : "Бланки можно заказать у Ирмы утром";
            var hint = new Rect(24,22,322,36);
            Frame(hint,false);
            Label(hint,action,center,16,Ivory);
            float keyWidth = IsNewApplicant ? 372 : 237;
            var keys = new Rect(width-keyWidth-24,22,keyWidth,36);
            Frame(keys,false);
            Label(keys,IsNewApplicant ? "Shift+Esc · К разговору     Del · Отказать" : "Shift+Esc · К разговору",center,16,Ivory);
            DrawDeskReticle(width,height,worldFocusActive);
        }
    }
}
