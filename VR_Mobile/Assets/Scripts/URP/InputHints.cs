// On-screen button names that match the device you are playing with right now:
// keyboard + mouse, Xbox pad, PlayStation pad, Meta Quest controllers or phone touch buttons.
using UnityEngine;
using UnityEngine.InputSystem;

public static class InputHints
{
    public enum Act { Light, Heavy, Dodge, Block, Kick, JumpSlam, Spin, Mount, Lock, Wolf, Pray, Pause }

    enum Dev { Keyboard, Xbox, PlayStation, Quest, Touch }

    static Dev Current()
    {
        if (CoWVR.Active) return Dev.Quest;
        if (CoWMobile.Active) return Dev.Touch;
        var pad = Gamepad.current;
        if (pad == null) return Dev.Keyboard;
        double kbT = System.Math.Max(Keyboard.current != null ? Keyboard.current.lastUpdateTime : 0, Mouse.current != null ? Mouse.current.lastUpdateTime : 0);
        if (kbT > pad.lastUpdateTime + 0.5) return Dev.Keyboard;   // last touched the keyboard / mouse
        return pad is UnityEngine.InputSystem.DualShock.DualShockGamepad ? Dev.PlayStation : Dev.Xbox;
    }

    public static string Key(Act a)
    {
        switch (Current())
        {
            case Dev.Quest:
                switch (a) { case Act.Light: return "RT"; case Act.Heavy: return "R GRIP"; case Act.Dodge: return "R STICK BACK"; case Act.Block: return "LT / RAISE SHIELD"; case Act.Kick: return "B";
                    case Act.JumpSlam: return "A"; case Act.Spin: return "X"; case Act.Mount: return "L GRIP"; case Act.Lock: return "-"; case Act.Wolf: return "Y"; case Act.Pray: return "Y"; default: return "MENU"; }
            case Dev.Touch:
                switch (a) { case Act.Light: return "ATTACK"; case Act.Heavy: return "HEAVY"; case Act.Dodge: return "DODGE"; case Act.Block: return "BLOCK"; case Act.Kick: return "KICK";
                    case Act.JumpSlam: return "SLAM"; case Act.Spin: return "SPIN"; case Act.Lock: return "LOCK"; case Act.Mount: return "HORSE"; case Act.Wolf: return "-"; case Act.Pray: return "ATTACK"; default: return "II"; }
            case Dev.PlayStation:
                switch (a) { case Act.Light: return "R2"; case Act.Heavy: return "CIRCLE"; case Act.Dodge: return "R1"; case Act.Block: return "L2"; case Act.Kick: return "L3";
                    case Act.JumpSlam: return "SQUARE"; case Act.Spin: return "L1"; case Act.Mount: return "TRIANGLE"; case Act.Lock: return "R3"; case Act.Wolf: return "D-PAD UP"; case Act.Pray: return "SHARE"; default: return "OPTIONS"; }
            case Dev.Xbox:
                switch (a) { case Act.Light: return "RT"; case Act.Heavy: return "B"; case Act.Dodge: return "RB"; case Act.Block: return "LT"; case Act.Kick: return "L3";
                    case Act.JumpSlam: return "X"; case Act.Spin: return "LB"; case Act.Mount: return "Y"; case Act.Lock: return "R3"; case Act.Wolf: return "D-PAD UP"; case Act.Pray: return "VIEW"; default: return "MENU"; }
            default:
                switch (a) { case Act.Light: return "LEFT CLICK"; case Act.Heavy: return "R"; case Act.Dodge: return "SPACE"; case Act.Block: return "RIGHT CLICK"; case Act.Kick: return "E";
                    case Act.JumpSlam: return "G"; case Act.Spin: return "Z"; case Act.Mount: return "F"; case Act.Lock: return "Q"; case Act.Wolf: return "V"; case Act.Pray: return "Q"; default: return "ESC"; }
        }
    }

    // [KEY]  ACTION
    public static string Prompt(Act a, string label) => "[" + Key(a) + "]  " + label;
}
