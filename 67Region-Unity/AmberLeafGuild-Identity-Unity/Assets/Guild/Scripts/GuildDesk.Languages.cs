using System;
using System.Collections.Generic;
using System.Text;

namespace AmberLeaf
{
    internal enum ClipLanguage { Bob, Elvish, Infernal }

    public sealed partial class GuildDesk
    {
        private bool ElvishKnown { get; set; }
        private bool InfernalKnown { get; set; }
        private ClipLanguage VisitorClipLanguage => novelSpeaker == VeyraName ? ClipLanguage.Infernal : ClipLanguage.Bob;
        private bool CanTuneVisitorClip => !cardReplyPending && !bobPaperLinePending && CreatureClipReceived && AtCounter && panel is (Panel.Visitor or Panel.Profile) &&
            (novelSpeaker == VeyraName || novelSpeaker == GuildSlime.CharacterName) && !KnowsClipLanguage(VisitorClipLanguage);

        private bool KnowsClipLanguage(ClipLanguage language) => language switch
        {
            ClipLanguage.Bob => BobLanguageKnown,
            ClipLanguage.Elvish => ElvishKnown,
            ClipLanguage.Infernal => InfernalKnown,
            _ => false
        };

        private void LearnClipLanguage(ClipLanguage language)
        {
            if (!CreatureClipReceived || panel != Panel.ClipCipher || KnowsClipLanguage(language)) return;
            switch (language)
            {
                case ClipLanguage.Elvish:
                    ElvishKnown = true;
                    return;
                case ClipLanguage.Bob:
                    BobLanguageKnown = true;
                    break;
                case ClipLanguage.Infernal:
                    InfernalKnown = true;
                    break;
                default:
                    return;
            }

            // Replay the current beat in translation when the player puts down the lens.
            visitorLineProgress.Clear();
            legacyVisitorGreetingSeen = false;
            if (!NarrativeWeek || !AtCounter) return;
            Visitor guest = visitors[activeVisitor];
            string bookmark = weekInterlude != null ? weekInterlude + "@" + dayNumber + "/" + activeVisitor :
                WeekGuestScene(guest, CurrentConversation(guest));
            if (bookmark != null && weekBookmarks.TryGetValue(bookmark, out var mark))
                mark.pagesRead = 0;
        }

        private readonly Dictionary<string, string> slimeLines = new(StringComparer.Ordinal);

        private string HeardSpeech(string speaker, string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return line;
            if (speaker == VeyraName && !InfernalKnown) return InfernalSpeech(line);
            if (speaker != GuildSlime.CharacterName || line == BobPaperLine) return line;
            if (!BobLanguageKnown)
            {
                if (!slimeLines.TryGetValue(line, out var bubbles))
                    slimeLines[line] = bubbles = GuildSlime.InSlimeLanguage(line);
                return bubbles;
            }
            // The original hall scene stores Bob's greeting as a squeak.
            return line == GuildSlime.Greeting ? "Боб пришёл за работой. Есть что прибрать?" : line;
        }

        private readonly Dictionary<string, string> infernalLines = new(StringComparer.Ordinal);
        private static readonly string[] InfernalRoots = {
            "гар", "вар", "зур", "рах", "нар", "кэш", "аз", "дар", "мор", "веш", "аш", "кур", "заг", "тэр", "шар", "рэн"
        };
        private static readonly string[] InfernalEndings = {
            "ан", "ак", "а", "эш", "им", "ат", "ир", "атта", "ин", "ор", "аи", "эт", "ум", "аат", "эс", "и"
        };

        // Transcribe each word consistently. The same Cyrillic syllables go to the page and the Russian voice.
        private string InfernalSpeech(string line)
        {
            if (infernalLines.TryGetValue(line, out string spoken)) return spoken;
            var words = new StringBuilder(line.Length);
            for (int i = 0; i < line.Length;)
            {
                if (!char.IsLetter(line[i]))
                {
                    words.Append(line[i++]);
                    continue;
                }
                int start = i;
                uint hash = 2166136261u;
                while (i < line.Length && char.IsLetter(line[i]))
                    hash = unchecked((hash ^ char.ToLowerInvariant(line[i++])) * 16777619u);
                string word = line.Substring(start, i - start).ToLowerInvariant();
                string sound = word switch
                {
                    "я" => "ша", "вы" or "ты" => "тан", "и" => "эр", "в" or "во" => "ха",
                    "к" or "ко" => "ри", "не" => "вош", "да" => "зар", "нет" => "нош",
                    "вейра" => "вейра", "добрый" or "доброе" => "ваз", "день" => "гараш",
                    "след" or "следы" => "дэш", "люди" or "людей" => "ашар",
                    "знак" or "знаки" => "зек", "печать" or "печати" => "харум",
                    _ => InfernalRoots[hash % (uint)InfernalRoots.Length] +
                        InfernalEndings[(hash >> 8) % (uint)InfernalEndings.Length]
                };
                if (char.IsUpper(line[start]))
                    words.Append(char.ToUpperInvariant(sound[0])).Append(sound, 1, sound.Length - 1);
                else words.Append(sound);
            }
            return infernalLines[line] = words.ToString();
        }
    }
}
