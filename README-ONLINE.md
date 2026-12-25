# Sky Journey — invite-only online co-drive pilot (source only)

This branch adds a **real Unity Relay transport path**, not a menu mock-up. A private room has 2, 3 or 4 total players. One friend hosts, then shares the short join code privately; other friends join from their own phones. Relay routes the traffic, so a dedicated publicly exposed server, router forwarding or public IP is not required. Direct connection uses DTLS and anonymous UGS authentication.

## Owner setup required before the first online test

1. Open the existing Amiri Offroad project's Unity 6 editor (match the repository's ProjectVersion; use a supported Unity 6.0 patch). Let Package Manager restore the pinned packages in `Packages/manifest.json`.
2. In **Edit → Project Settings → Services**, link the project to your **existing** Unity Cloud project for Amiri Offroad. If Unity offers a different organization or a new project, stop and select the correct existing one.
3. In your own Unity Dashboard, verify Authentication (anonymous sign-in) and Relay are available/active for that project and environment. Review the plan, quota and prices first. Do not enable billing, purchase a plan, or create another account for this pilot. This source does not perform those actions; if the service isn't available within your allowed plan, stop and use offline mode. Official documentation: https://docs.unity.com/en-us/mps-sdk/tutorials/relay-and-ngo and https://docs.unity.com/en-us/authentication/get-started.
4. Prepare/build the project normally. For private side-by-side mobile testing use the team's isolated local-test APK, not the current production update. All phones must have the same candidate version, the same cloud project, and distinct device authentication identities.
5. In the game choose **PLAY WITH FRIENDS → room size 2, 3, or 4 → CREATE INVITE ROOM**. Wait for the code, then send it to your friends yourself. Friends tap **PLAY WITH FRIENDS → enter the code → JOIN WITH CODE**. Tap **DRIVE TOGETHER** to enter the same starting island. The host may start first; late joiners spawn at the host's current stage checkpoint. Room count updates when the connected guests complete their handshake. Tap the in-race room badge to copy the code locally.

## Behavior and limits

- Offline journey never initializes UGS and keeps its existing saves. Online run progress is separate and not saved over the offline journey. Returning to main menu closes the room or leaves it. If the host exits or internet drops, guests see a disconnected status and can continue a local, unsaved run or return to the menu. No host migration or auto-reconnect.
- The existing Cruiser mesh is used by all friends in the pilot, including low-poly interpolated remote car visuals; private BMW packs are not transferred. Each player runs their normal local physics, and the host relays identity-checked finite poses at about 10 Hz. The other cars interpolate 120 ms; wheels/paint follow snapshots. Online cars are non-colliding to avoid unfair remote pushes on narrow roads. Independent checkpoint progress and stage streaming remain intact; remote cars outside the streamed island disappear and reappear when their surface is loaded. Network snapshots continue while your local driving pause menu is open.
- A simple fixed-size binary protocol, host-assigned identities, cap of 4, per-client send throttle and finite range checks protect ordinary private play. It is **not authoritative competitive physics**, ranked racing, anti-cheat, synchronized mud deformation or collision gameplay. Do not treat it as a production multiplayer release. No recording, chat, file uploads, analytics or secret keys were added.
- Network bandwidth: worst-case application pose payload approximately 5.4 kB/s outgoing for host and 0.52 kB/s outgoing per client at 4 players (before transport overhead), with three remote visuals maximum.
- No live Relay request or APK has been run by the developer in preparing this branch. The service must be linked and tested on two or more devices. Without a linked cloud project the game gives a clear error; the offline mode still works.

## Device acceptance checklist

- Two real phones, one hosting a room of two, second joins: both see two connected; enter stage, drive/turn, observe the remote car moving. Brake then pause one phone: the other keeps driving. Verify code and reconnect behavior. 
- Repeat with room sizes three and four. Check a fifth client is refused. Verify unrelated room codes don't join. Try invalid and expired code; verify no stuck connecting after timeout or cancellation.
- Join after host advances a stage; both start on the same checkpoint section, progress independently, and reconnect renders friends on the same streamed island. Test leaving, host exits and network interruption; verify remote ghosts disappear, status is clear, and offline saved stage is unchanged.
- Inspect console for package/import errors; profile 4-player device performance and data transfer. Do not publish until actual Android and cross-network tests pass.
