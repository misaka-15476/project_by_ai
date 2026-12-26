#nullable enable
using System;
using ChronoEcho.Core;
using UnityEngine;

namespace ChronoEcho.Presentation
{
    /// <summary>
    /// Unity PlayerPrefs adapter implementing ChronoEcho.Core.ISaveStorage safely.
    /// Wraps all PlayerPrefs calls in try/catch so restricted sandboxes never crash.
    /// </summary>
    public sealed class UnityPlayerPrefsStorage : ISaveStorage
    {
        public string? GetItem(string key)
        {
            if (GameBootstrap.ProEdition) key="Pro."+key;
            if (string.IsNullOrEmpty(key)) return null;
            try
            {
                return PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key, string.Empty) : null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CHRONO-ECHO] PlayerPrefs GetItem failed: " + ex.Message);
                return null;
            }
        }

        public void SetItem(string key, string value)
        {
            if (GameBootstrap.ProEdition) key="Pro."+key;
            if (string.IsNullOrEmpty(key)) return;
            try
            {
                PlayerPrefs.SetString(key, value ?? string.Empty);
                PlayerPrefs.Save();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CHRONO-ECHO] PlayerPrefs SetItem failed: " + ex.Message);
            }
        }
    }
}
