using UnityEngine;

namespace MeshWeaponSystem
{
    /// <summary>
    /// Small collection of string helpers shared across the MeshWeaponSystem namespace.
    /// </summary>
    internal static class StringUtils
    {
        /// <summary>
        /// Returns the first <paramref name="length"/> characters of <paramref name="guid"/>
        /// (or the full string if it is shorter).  Safe to call with null or empty input.
        /// </summary>
        public static string ShortId(string guid, int length = 8)
        {
            if (string.IsNullOrEmpty(guid)) return "(empty)";
            return guid.Substring(0, Mathf.Min(length, guid.Length));
        }
    }
}
