using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private GuildFocusOutline focusOutline;
        private bool worldFocusActive;

        private void UpdateWorldFocus()
        {
            Renderer[] renderers = null;
            if (panel == Panel.RequestBoard && !ControlMenuOpen && readingBoardMission == null)
            {
                Vector2 pointer = Input.mousePosition;
                int slot = BoardNoteUnderPointer(new Vector2(pointer.x / Screen.width, pointer.y / Screen.height));
                renderers = missionOffice.NoteArt(slot);
            }
            else if (panel == Panel.CardInspection && !ControlMenuOpen)
            {
                var station = PointedStation(out _);
                if (station && station.station == GuildStation.Kind.Registry) renderers = station.FocusRenderers;
            }
            else if (FreeCardView && panel == Panel.Enrollment && !ControlMenuOpen)
            {
                if (PointedEnrollmentCard) renderers = identity.FocusRenderers;
                else if (PointedEnrollmentRecipient) renderers = visitors[activeVisitor].actor.FocusRenderers;
            }
            else if ((StandingAtDesk || panel == Panel.MissionReview && !filingRequest.HasValue) && !ControlMenuOpen && !guildClosed)
            {
                if (panel == Panel.None && TrainingInProgress && !CanUseMorningDesk)
                {
                    if (!MentorOpeningGuild && LookingAtActor(mentor)) renderers = mentor.FocusRenderers;
                }
                else
                {
                    var station = PointedStation(out _);
                    if (CanUseStation(station)) renderers = station.FocusRenderers;
                    else if (CanUseMorningDesk && LookingAtActor(mentor)) renderers = mentor.FocusRenderers;
                    else if (!station && AtCounter && PointedGuest() is GuildActor actor)
                        renderers = actor.FocusRenderers;
                }
            }
            worldFocusActive = renderers != null && renderers.Length > 0;
            focusOutline.Show(renderers);
        }
    }
}
