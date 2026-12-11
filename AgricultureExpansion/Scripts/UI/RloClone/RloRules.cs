#nullable enable
using System;

namespace AgricultureExpansion.UI.RloClone
{
    /// <summary>Exact visual constants from Real Life Overhaul (Core/GameUi/LookRules.cs).</summary>
    public static class RloLookRules
    {
        public const float SubtitleSize = 27f;
        public const float BodySize = 28.68f;
        public const float LabelSize = BodySize;
        public const float HeadingSize = 24f;
        public const float ChipSize = 21f;
        public const float NoteSize = 24f;
        public const float LineSpacing = 8f;

        public const float RuleHeight = 2f;
        public const float AccentWidth = 88f;
        public const float AccentHeight = 8f;
        public const float MeterHeight = 14f;
        public const float MarkSize = 30f;
        public const float HeadingTracking = 6f;
        public const float ChipTracking = 4f;

        public const int CompanyAccent = 0x344EB0; // RealLifeCompany exact blue
        public const int CampusAccent = 0xA86028;  // RealLifeCampus exact orange
        public const int Slate = 0x596975;

        public static string Label(string? label)
        {
            if (string.IsNullOrEmpty(label)) return string.Empty;
            int end = label!.Length;
            while (end > 0 && (label[end - 1] == ' ' || label[end - 1] == ':' || label[end - 1] == '：'))
                end--;
            return end == label.Length ? label : label.Substring(0, end);
        }

        public static float Clamp(float share)
        {
            if (!(share > 0f)) return 0f;
            return share > 1f ? 1f : share;
        }
    }

    public enum RloPartKind
    {
        Heavy,
        Light,
        Buttons
    }

    /// <summary>Exact left-pane layout metrics from Real Life Overhaul (Core/GameUi/LeftPaneRules.cs).</summary>
    public static class RloLeftPaneRules
    {
        public const int PadLeft = 56;
        public const int PadRight = 14;
        public const int PadTop = 40;
        public const int PadBottom = 34;
        public const int Gutter = 36;
        public const float BarWidth = 12f;
        public const float DefaultRoom = 843f;
        public const float RowGap = 24f;
        public const float PairGap = 28f;
        public const float Slack = 2f;
        public const float BodySpacing = 14f;
        public const float GroupPadX = 24f;
        public const float GroupPadTop = 20f;
        public const float GroupPadBottom = 22f;
        public const float GroupSpacing = 12f;
        public const float EntryPadLeft = 18f;
        public const float EntryPadRight = 6f;
        public const float EntryPadY = 8f;
        public const float MarkWidth = 5f;
        public const float ChipsShare = 0.42f;

        public static float LabelWidth(float label, float value, float room, float gap)
        {
            float l = label > 0f ? label : 0f;
            float v = value > 0f ? value : 0f;
            if (!(room > 0f)) return l;
            if (l + v + gap <= room) return l;
            float half = room * 0.5f;
            if (l <= half) return l;
            if (v <= half) return room - v - gap > 0f ? room - v - gap : 0f;
            float each = (room - gap) * 0.5f;
            return each > 0f ? each : 0f;
        }

        public static bool OneLine(float label, float value, float room, float gap)
        {
            float l = label > 0f ? label : 0f;
            float v = value > 0f ? value : 0f;
            return room > 0f && l + v + gap <= room;
        }

        public static float Half(float room)
        {
            float half = (room - PairGap) * 0.5f;
            return half > 0f ? half : 0f;
        }

        public static bool ChipsBelow(float chips, float room) => room > 0f && chips > room * ChipsShare;

        public static int FootRows(RloPartKind[] kinds, int count, bool[] toFoot)
        {
            if (kinds == null || toFoot == null) return 0;
            if (count > kinds.Length) count = kinds.Length;
            if (count > toFoot.Length) count = toFoot.Length;
            int last = -1;
            for (int i = 0; i < count; i++)
            {
                if (kinds[i] == RloPartKind.Heavy) last = i;
            }
            int moved = 0;
            for (int i = 0; i < count; i++)
            {
                bool go = kinds[i] == RloPartKind.Buttons && i > last;
                toFoot[i] = go;
                if (go) moved++;
            }
            return moved;
        }

        public static float KeepOffset(bool samePage, float offset, float content, float view)
        {
            if (!samePage || !(offset > 0f)) return 0f;
            float most = content - view;
            if (!(most > 0f)) return 0f;
            return offset < most ? offset : most;
        }

        public static bool SamePage(string? last, string? now) =>
            string.Equals(last ?? string.Empty, now ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>Exact button flow math from Real Life Overhaul (Core/GameUi/ButtonRules.cs).</summary>
    public static class RloButtonRules
    {
        public const float Gap = 20f;
        public const float Height = 80f;
        public const float RowPadding = 20f;
        public const float TextRoom = 80f;
        public const float Least = 160f;

        public static float Need(float wordsWidth)
        {
            float need = (wordsWidth > 0f ? wordsWidth : 0f) + TextRoom;
            return need > Least ? need : Least;
        }

        public static int Place(float width, float[] needs, int count, int[] line, float[] x, float[] w)
        {
            if (count <= 0 || needs == null || line == null || x == null || w == null) return 0;
            int minLen = Math.Min(Math.Min(needs.Length, line.Length), Math.Min(x.Length, w.Length));
            if (count > minLen) count = minLen;
            float room = width > 0f ? width : 0f;
            int lines = 0, first = 0;
            while (first < count)
            {
                float used = Needed(needs[first]);
                int last = first;
                while (last + 1 < count && used + Gap + Needed(needs[last + 1]) <= room)
                {
                    last++;
                    used += Gap + Needed(needs[last]);
                }
                Line(room, needs, first, last, lines, line, x, w);
                lines++;
                first = last + 1;
            }
            return lines;
        }

        public static float Block(int lines) => lines > 0 ? lines * Height + (lines - 1) * Gap : 0f;
        public static float RowHeight(int lines) => lines > 0 ? Block(lines) + 2f * RowPadding : 0f;

        public static float Top(float rowHeight, int lines, int lineIndex)
        {
            float spare = rowHeight - Block(lines);
            float start = spare > 0f ? spare * 0.5f : 0f;
            return start + lineIndex * (Height + Gap);
        }

        private static void Line(float room, float[] needs, int first, int last, int index, int[] line, float[] x, float[] w)
        {
            int k = last - first + 1;
            float share = (room - (k - 1) * Gap) / k;
            bool equal = true;
            float total = 0f;
            for (int i = first; i <= last; i++)
            {
                float need = Needed(needs[i]);
                total += need;
                equal &= need <= share;
            }
            float extra = (room - (k - 1) * Gap - total) / k;
            float at = 0f;
            for (int i = first; i <= last; i++)
            {
                float width = equal ? share : Needed(needs[i]) + extra;
                if (i == last) width = room - at;
                if (width < 0f) width = 0f;
                if (width > room) width = room;
                line[i] = index;
                x[i] = at;
                w[i] = width;
                at += width + Gap;
            }
        }

        private static float Needed(float need) => need > 0f ? need : 0f;
    }
}
