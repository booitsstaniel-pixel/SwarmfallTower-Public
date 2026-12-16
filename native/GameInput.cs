using System.Collections.Generic;

namespace Swarmfall
{
    // Platform-neutral input vocabulary. Desktop key events and Android touch controls
    // both feed this state; the simulation never needs to know which device produced it.
    public enum GameButton
    {
        None,
        A, D, W, S,
        Left, Right, Up, Down,
        Shift, Control, Space,
        R, E, Q, C, Escape, P, M,
        D1, D2, D3, D4,
        X, B
    }

    public sealed class GameInput
    {
        readonly HashSet<GameButton> down = new HashSet<GameButton>();
        readonly HashSet<GameButton> pressed = new HashSet<GameButton>();

        public float LookX, LookY;
        public int MouseX, MouseY;
        public bool Clicked;
        // Scrolling this frame in screen pixels; positive moves further down a list (mouse wheel, finger drag).
        public float ScrollY;

        public void Press(GameButton button)
        {
            if (button == GameButton.None) return;
            if (down.Add(button)) pressed.Add(button);
        }

        public void Release(GameButton button)
        {
            down.Remove(button);
        }

        public void Clear()
        {
            down.Clear();
            pressed.Clear();
        }

        public bool IsDown(GameButton button) { return down.Contains(button); }
        public bool WasPressed(GameButton button) { return pressed.Contains(button); }

        public void EndFrame()
        {
            pressed.Clear();
            LookX = LookY = ScrollY = 0;
            Clicked = false;
        }
    }
}
