using UnityEngine;

public static class GameSettings
{
    private const string StrafeKey = "setting.strafeMovement";

    // On = always strafing, Off = never strafing. Defaults to On.
    public static bool StrafeMovement
    {
        get => PlayerPrefs.GetInt(StrafeKey, 1) == 1;
        set
        {
            PlayerPrefs.SetInt(StrafeKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}