using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using GTA.Native;
using SHWEZOV.RP.Core;

namespace SHWEZOV.RP.UI;

/// <summary>
/// Reversible lease for a loaded GXT string. Never writes past the original
/// UTF-8 buffer and restores the original bytes when the phone app is removed.
/// </summary>
internal static class GxtLabelLease
{
    private const ulong GetLabelTextHash = 0x7B5280EBA9840C72;
    private const ulong DoesTextLabelExistHash = 0xAC09CA973C564252;
    private const int MaxProbeBytes = 16384;
    private static readonly Dictionary<string, byte[]> Originals = new(StringComparer.Ordinal);

    private static readonly string[] Donors =
    {
        "ROUL_RULE_2", "ROUL_RULE_1", "TCP_RULE_3",
        "PM_INF_PLLB00", "PM_INF_CTRB_KO", "PM_INF_CTRB_SU", "PM_INF_CTRB_N",
        "PM_INF_CTRB", "PM_SCR_CARBODY", "PM_SOC_PLY", "PM_INF_PLLB3",
        "PM_INF_WEPB", "PM_SOC_CRW", "PM_INF_PLLB", "PM_INF_AVJB", "PM_INF_CRWB",
        "FMSPR_HLP_28", "DANCE_S_K", "DANCE_S",
        "MP_FHAN_1", "MP_PROP_79DES", "MP_HOCW_1", "MP_HH_1", "MP_PROP_92DES",
        "MP_HDEN_1", "MP_PROP_87DES", "MP_PROP_89DES", "MP_SOTW_1",
        "MP_PROP_81DES", "MP_PROP_90DES",
        "CELL_223", "CELL_224", "CELL_228", "CELL_230", "CELL_231", "CELL_234",
        "CELL_235", "CELL_236", "CELL_237", "CELL_238", "CELL_239", "CELL_242"
    };

    public static bool TryAcquire(string text, out string label, out string reason)
    {
        label = string.Empty;
        reason = "no loaded GXT donor has enough original capacity";
        int required = Encoding.UTF8.GetByteCount(text ?? string.Empty) + 1;

        foreach (string candidate in Donors)
        {
            try
            {
                if (Originals.ContainsKey(candidate)) continue;
                if (!Function.Call<bool>((Hash)DoesTextLabelExistHash, candidate)) continue;

                IntPtr address = Function.Call<IntPtr>((Hash)GetLabelTextHash, candidate);
                if (address == IntPtr.Zero) continue;

                int length = 0;
                while (length < MaxProbeBytes && Marshal.ReadByte(address, length) != 0)
                    length++;
                if (length >= MaxProbeBytes) continue;

                byte[] original = new byte[length + 1];
                Marshal.Copy(address, original, 0, original.Length);
                if (required > original.Length) continue;

                byte[] replacement = Encoding.UTF8.GetBytes((text ?? string.Empty) + "\0");
                Marshal.Copy(replacement, 0, address, replacement.Length);
                Originals[candidate] = original;
                label = candidate;
                reason = "donor=" + candidate + " capacity=" + original.Length + " required=" + required;
                return true;
            }
            catch (Exception ex)
            {
                FileLogger.Info("IFRUIT-GXT", "Donor rejected " + candidate + ": " + ex.GetType().Name + " " + ex.Message);
            }
        }

        return false;
    }

    public static void Restore(string label)
    {
        if (!Originals.TryGetValue(label, out byte[]? original)) return;
        try
        {
            if (Function.Call<bool>((Hash)DoesTextLabelExistHash, label))
            {
                IntPtr address = Function.Call<IntPtr>((Hash)GetLabelTextHash, label);
                if (address != IntPtr.Zero)
                {
                    Marshal.Copy(original, 0, address, original.Length);
                    FileLogger.Info("IFRUIT-GXT", "Restored donor " + label);
                }
                else FileLogger.Info("IFRUIT-GXT", "Could not resolve donor during restore: " + label);
            }
        }
        catch (Exception ex)
        {
            FileLogger.Error("IFRUIT-GXT", "Failed to restore donor " + label, ex);
        }
        Originals.Remove(label);
    }
}
