using System;
using Verse;

namespace SpoilCheck.Compat
{
    /// <summary>
    /// Permanent, ABI-major-independent compatibility reporting endpoint.
    ///
    /// Design contract across ALL future major versions (v1, v2, v3, ...):
    /// - Namespace: SpoilCheck.Compat
    /// - Type name: SpoilCheckCompatEndpoint
    /// - Method:    ReportBridgeHandshake(...) using strictly BCL primitives (string, int)
    ///
    /// Even if a mod's SpoilCheckBridge fails normal SpoilCheckAbiV* binding (for example due to an
    /// incompatible major ABI version, missing handshake, or binding exception), it can still report
    /// its technical compatibility diagnostic here without leaking any secret IDs or content.
    /// </summary>
    public static class SpoilCheckCompatEndpoint
    {
        public static void ReportBridgeHandshake(
            string modPackageId,
            string modName,
            string bridgeVersion,
            int expectedApiMajor,
            int minApiMinor,
            int detectedHostMajor,
            int detectedHostMinor,
            int statusCode,
            string reasonCode,
            string detailMessage)
        {
            try
            {
                ModCompatibilityManager.RecordReportedHandshake(
                    modPackageId,
                    modName,
                    bridgeVersion,
                    expectedApiMajor,
                    minApiMinor,
                    detectedHostMajor,
                    detectedHostMinor,
                    statusCode,
                    reasonCode,
                    detailMessage);
            }
            catch (Exception ex)
            {
                Log.Warning($"[SpoilCheck.Compat] Isolated error while recording bridge handshake: {ex.Message}");
            }
        }
    }
}
