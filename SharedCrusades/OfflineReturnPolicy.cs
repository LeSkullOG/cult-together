namespace Flock.SharedCrusades;

internal static class OfflineReturnPolicy
{
    internal static bool ShouldUseNativeExit(bool sessionActive, bool couchCoopActive, int playerCount) =>
        !sessionActive && (playerCount == 1 || (couchCoopActive && playerCount == 2));
}
