using System.Globalization;

namespace ChronoEcho.Core
{
    // R3 appends JumpHeld, CancelEcho, AimX and AimY to the legacy 6-8 columns.
    public static class ChapterRouteInput
    {
        public static InputFrame Parse(string row, int tick)
        {
            var data = row.Split(',');
            var input = InputFrame.CreateEmpty(tick);
            input.MoveX = float.Parse(data[0], CultureInfo.InvariantCulture);
            input.MoveY = float.Parse(data[1], CultureInfo.InvariantCulture);
            input.JumpPressed = data[2] == "1";
            input.DashPressed = data[3] == "1";
            input.SlashPressed = data[4] == "1";
            input.EchoPressed = data[5] == "1";
            input.Freeze = data.Length > 6 && data[6] == "1";
            input.AttackHeld = data.Length > 7 && data[7] == "1";
            input.JumpHeld = data.Length < 9 || data[8] == "1";
            input.CancelEcho = data.Length > 9 && data[9] == "1";
            if (data.Length >= 12)
            {
                input.AimX = float.Parse(data[10], CultureInfo.InvariantCulture);
                input.AimY = float.Parse(data[11], CultureInfo.InvariantCulture);
            }
            return input;
        }
    }
}
