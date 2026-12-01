using System.Collections.Generic;

namespace MP1.Game
{
    public static class JamShots
    {
        public const int MaxOnScreen = 3;
        public const int JamIdBase = 1000000;
        public static int TargetId(int shotId) => JamIdBase + shotId;
        public static bool IsShot(int targetId) => targetId >= JamIdBase;
        public static bool IsFinalWave(int wave, int count) => count > 0 && wave == count;
        public static string TargetLine(string clue, int typed, int total, char shot, bool fill, bool japanese, bool firstWave, bool jammed)
        {
            string line = shot != '\0' ? $"<color=#FF4FD8>ĐẠN NHIỄU · gõ <b>{shot}</b> để phá</color>"
                : clue != null ? (jammed ? $"MỤC TIÊU · <color=#FF4FD8>#%&@?</color> · {typed}/{total} chữ" : $"MỤC TIÊU · <noparse>{clue}</noparse> · {typed}/{total} chữ")   // the jam hides the clue here too
                : fill ? $"Gõ chữ còn thiếu ({(japanese ? "tiếng Nhật, IME" : "tiếng Anh")}), trái → phải"
                : japanese ? "Gõ cả từ tiếng Nhật" : "Gõ cả từ tiếng Anh";
            if (clue == null && shot == '\0' && firstWave) line += " · mỗi chữ đúng = 1 phát bắn";
            return line + (jammed ? " · <color=#FF4FD8>NHIỄU</color>" : "");
        }
        public const float JamSeconds = 1.5f;
        const string English = "abcdefghijklmnopqrstuvwxyz";
        const string Japanese = "あいうえおかきくけこさしすせそたちつてとなにぬねのはひふへほまみむめもやゆよらりるれろわをん";

        public static float NextFireDelay(Difficulty d, bool slow) =>
            (d == Difficulty.Easy ? 5f : d == Difficulty.Normal ? 3.8f : d == Difficulty.Hard ? 3.5f : 3.2f) * (slow ? 1.3f : 1f);

        public static float TravelSeconds(Difficulty d, bool slow) =>
            (d == Difficulty.Easy ? 5f : d == Difficulty.Normal ? 4.1f : d == Difficulty.Hard ? 3.9f : 3.6f) * (slow ? 1.3f : 1f);

        public static char PickChar(int seed, bool japanese, ISet<char> onScreen, ISet<char> wordFirstLetters = null)
        {
            string chars = japanese ? Japanese : English;
            int start = (int)((uint)seed % (uint)chars.Length);
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < chars.Length; i++)
                {
                    char c = chars[(start + i) % chars.Length];
                    if ((onScreen == null || !onScreen.Contains(c)) &&
                        (pass == 1 || japanese || wordFirstLetters == null || !wordFirstLetters.Contains(c))) return c;
                }
            return '\0';
        }
    }
}
