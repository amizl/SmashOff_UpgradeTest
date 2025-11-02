// All log calls now controlled by debug level flags
// Add this to your existing NetworkUnit.cs script

using UnityEngine;

public static class LogControl
{
    // Set these flags to enable/disable debug levels
    [SerializeField] public static bool Debug_Lvl1 = false; //Always on. Use only for critical errors or must-see logs.
    [SerializeField] public static bool Debug_Lvl2 = false; //Use for game logic checkpoints(e.g., spawning, HP changes).
    [SerializeField] public static bool Debug_Lvl3= false;//Use for detailed network/flow tracking (e.g., movement steps, VFX).
    [SerializeField] public static bool Debug_Lvl4 = false;//Use for spammy internals (e.g., grid position deltas, minor UI updates).
}

// Usage Example:
// if (LogControl.Debug_Lvl2)
//     Debug.LogError($"[Server] Invalid move to {newPosition}!");
//
// if (LogControl.Debug_Lvl3)
//     Debug.LogError($"[Server] Move failed => cell is occupied or invalid.");
