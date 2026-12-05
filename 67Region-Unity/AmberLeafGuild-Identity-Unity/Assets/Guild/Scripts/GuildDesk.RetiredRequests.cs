using System;
using System.Linq;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private const int StoneRequestStamp = 11;
        private const string PreviousStoneTitle = "Небесное стекло";

        private bool RemoveRetiredRequests(DayBook book)
        {
            // Stamp 11 stays the same so accepted and completed copies of the stone order carry over.
            bool changed = false;
            T[] Keep<T>(T[] items, Func<T, bool> keep)
            {
                if (items == null) return null;
                T[] filtered = items.Where(keep).ToArray();
                changed |= filtered.Length != items.Length;
                return filtered;
            }

            bool Available(int id) => id is not (12 or 13);
            book.completed = Keep(book.completed, Available);
            book.incoming = Keep(book.incoming, Available);
            book.postedRequests = Keep(book.postedRequests, Available);
            book.requests = Keep(book.requests, request => Available(request.contract));
            book.active = Keep(book.active, report => Available(report.contract));
            book.morningLosses = Keep(book.morningLosses, report => Available(report.contract));
            book.news = Keep(book.news, item => item.hasReport ? Available(item.report.contract) :
                !item.text.EndsWith(" · Звёздная шкала", StringComparison.Ordinal) &&
                !item.text.EndsWith(" · Первый свет", StringComparison.Ordinal));

            GuildMission stones = contractById[StoneRequestStamp];
            foreach (SavedNews item in book.news ?? Array.Empty<SavedNews>())
            {
                if (!item.text.EndsWith(" · " + PreviousStoneTitle, StringComparison.Ordinal)) continue;
                changed = true;
                item.text = item.text[..^PreviousStoneTitle.Length] + stones.title;
            }
            foreach (LedgerPage page in book.ledger ?? Array.Empty<LedgerPage>())
            {
                page.rows = Keep(page.rows, row => Available(row.contract));
                foreach (LedgerRow row in page.rows ?? Array.Empty<LedgerRow>())
                {
                    if (row.contract != StoneRequestStamp || row.title == stones.title) continue;
                    changed = true;
                    row.title = stones.title;
                    if (row.action == LedgerAction.New) row.signer = stones.client;
                }
            }

            SavedShift shift = book.shift;
            if (shift?.visits == null) return changed;
            if ((int)shift.panel == 17)
            {
                changed = true;
                shift.panel = Panel.Journal;
            }
            foreach (SavedVisit visit in shift.visits)
            {
                if (!Available(visit.issued))
                {
                    changed = true;
                    visit.issued = -1;
                }
                if (!visit.hasReport || Available(visit.report.contract)) continue;
                changed = true;
                visit.hasReport = false;
                visit.report = null;
            }
            return changed;
        }
    }
}
