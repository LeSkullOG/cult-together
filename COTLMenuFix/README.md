# COTL MP Steam menu compatibility fix

Local companion for the exact inspected COTL MP Steam 0.1.0 DLL (SHA-256 `DD3BEC04E6CE9E025E6E11AD3BD2EB6EFE27E85EDDA8F056B02F1055ED00E390`). It leaves that DLL unchanged.

Observed failure: in solo play, opening Multiplayer from the pause menu and closing it leaves the native pause menu dim and unclickable. Reopening/closing the panel, Back and Escape did not recover it.

The original hub disables its parent CanvasGroup, then restores interaction in a later hub tick. This companion captures that specific parent before Close and restores its interaction immediately afterward. The original method continues to destroy the panel and release its own InputLock owner. Version 0.1.1 also handles Escape while that hub is visible by invoking its normal Hide method when needed. No global input-lock reset, save edit, scene change, player removal or networking change is added. The fix refuses a different original DLL hash or incompatible field/method layout.

Build: `dotnet build COTLMenuFix/COTLMenuFix.csproj -c Release`. Install `CultTogether.MenuFix.dll` under `BepInEx/plugins/CultTogetherMenuFix` with the game closed. Restart is required. Both online players should use matching mods, including this companion, because the multiplayer mod checks plugin hashes.

The close-control path and mouse Resume passed a live solo test with version 0.1.0. Reopening the hub worked. Escape did not dismiss the original hub, motivating the 0.1.1 fallback. Version 0.1.1 is now installed and matches the 0.4.1 installer. Its Escape fallback has not been tested in-game; the game was left closed at the user's request. Online hosting remains unverified.
