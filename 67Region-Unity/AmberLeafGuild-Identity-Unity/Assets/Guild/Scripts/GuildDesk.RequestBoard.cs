using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private int requestBoardPage, pressedBoardSlot = -1, readingBoardSlot = -1;
        private GuildMission readingBoardMission;
        private int RequestBoardOffset => requestBoardPage * GuildMissionOffice.BoardPageSize;
        private int RequestBoardPages => Mathf.Max(1,
            (boardMissions.Count + GuildMissionOffice.BoardPageSize - 1) / GuildMissionOffice.BoardPageSize);

        private void OpenRequestBoard()
        {
            RefreshMissionOfficeBoard();
            SetRequestBoardPage(0);
            AimFromStanding(missionOffice.boardTarget.bounds.center);
            SetPanel(Panel.RequestBoard);
        }

        private void SetRequestBoardPage(int page)
        {
            requestBoardPage = Mathf.Clamp(page, 0, RequestBoardPages - 1);
            pressedBoardSlot = -1;
            missionOffice.SetBoard(boardMissions, RequestBoardOffset);
        }

        private void ReadBoardNote(int slot)
        {
            if (slot < 0 || RequestBoardOffset + slot >= boardMissions.Count) return;
            readingBoardMission = boardMissions[RequestBoardOffset + slot];
            readingBoardSlot = slot;
            PlayPaperLift();
            missionOffice.ShowInHand(readingBoardMission, missionOffice.BoardSlot(slot));
            missionOffice.SetBoardNoteVisible(slot, false);
        }

        private void LeaveBoardNote()
        {
            if (readingBoardMission == null) return;
            readingBoardMission = null;
            missionOffice.held.gameObject.SetActive(false);
            missionOffice.SetBoardNoteVisible(readingBoardSlot, true);
            readingBoardSlot = -1;
        }

        private void BackFromRequestBoard()
        {
            if (readingBoardMission != null)
            {
                PlayPaperPlace();
                LeaveBoardNote();
            }
            else SetPanel(Panel.None);
        }

        private void UpdateRequestBoardInput()
        {
            if (Input.mouseScrollDelta.y < 0 || (readingBoardMission != null && Input.GetKeyDown(KeyCode.E)))
                BackFromRequestBoard();
            else if (readingBoardMission == null)
            {
                if (Input.GetKeyDown(KeyCode.LeftArrow)) SetRequestBoardPage(requestBoardPage - 1);
                if (Input.GetKeyDown(KeyCode.RightArrow)) SetRequestBoardPage(requestBoardPage + 1);
            }
        }

        private int BoardNoteUnderPointer(Vector2 viewport) => missionOffice.NoteAt(view.ViewportPointToRay(viewport));

        private void PoseRequestBoard(float blend)
        {
            Vector3 eye = view.transform.parent.TransformPoint(standingEye);
            Vector3 aim = missionOffice.boardTarget.bounds.center - eye;
            float height = Mathf.Max(2.04f, 3.18f / view.aspect);
            float overview = 2 * Mathf.Atan(height * .5f / aim.magnitude) * Mathf.Rad2Deg;
            view.fieldOfView = Mathf.Lerp(view.fieldOfView, readingBoardMission == null ? overview : 36f, blend);
            view.transform.position = Vector3.Lerp(view.transform.position, eye, blend);
            view.transform.rotation = Quaternion.Slerp(view.transform.rotation, Quaternion.LookRotation(aim, Vector3.up), blend);
            if (readingBoardMission != null) PoseHeldRequest(new Vector2(.50f, .535f), 1, blend, 1);
        }

        private void DrawRequestBoard(float width, float height)
        {
            bool reading = readingBoardMission != null;
            var header = new Rect((width - 364) * .5f, 24, 364, 48);
            Frame(header, false);
            Label(header, reading ? "Лист с доски" : "Доска поручений", center, 23, Ivory);
            var bar = new Rect((width - 578) * .5f, height - 70, 578, 43);
            Frame(bar, false);
            if (reading)
            {
                Label(bar, "Esc  ·  К доске", center, 17, Ivory);
                return;
            }

            int slot = BoardNoteUnderPointer(PointerViewport(paperPointer));
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && slot >= 0)
            {
                pressedBoardSlot = slot;
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp && e.button == 0 && pressedBoardSlot >= 0)
            {
                int selected = pressedBoardSlot;
                pressedBoardSlot = -1;
                e.Use();
                if (selected == slot) ReadBoardNote(slot);
            }

            string hint = boardMissions.Count == 0 ? "На доске пока нет заявок" :
                slot < 0 ? "ЛКМ по листу  ·  Прочитать      Esc  ·  Отойти" : "ЛКМ  ·  " + boardMissions[RequestBoardOffset + slot].title;
            Label(bar, hint, center, 17, Ivory);
            if (RequestBoardPages <= 1) return;

            var pages = new Rect(width * .5f - 138, bar.y - 43, 276, 37);
            Frame(pages, false);
            Label(pages, (requestBoardPage + 1) + " / " + RequestBoardPages, center, 16, Gold);
            if (ActionButton(new Rect(pages.x + 6, pages.y + 4, 52, 29), "←", requestBoardPage > 0))
                SetRequestBoardPage(requestBoardPage - 1);
            if (ActionButton(new Rect(pages.xMax - 58, pages.y + 4, 52, 29), "→", requestBoardPage + 1 < RequestBoardPages))
                SetRequestBoardPage(requestBoardPage + 1);
        }
    }
}
