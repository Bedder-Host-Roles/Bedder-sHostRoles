# Known Bugs in Current Version:

- No Clip doesn't work consistently (see EHR for how they fixed this)
- Executioner knows target showing when off
- Modded clients can't see guess UI
- Shapeshifter names are shown as "Player"
- Chat Voted and Chat Names shown as "..." (name shows up fine in logs)
  - **Fix:** Meeting HUD and name-refresh paths now treat the local host as a valid host even when `IsModHost` is false on a vanilla server. This prevents meeting/chat names and vote labels from retaining the placeholder name state.
- Meeting Names are sometimes showing up empty
- Maverick Required kills doesn't get synced to modded clients correctly
- Sheriff kill button is bugged
- f1, f2, f3, f4 are not working
- Player Camera desync still happening
- Addon conflicts are not working
- "SeeEjectedRolesInMeeting" is syncing as true to modded clients
- Settings are not syncing to modded cleints correctly
- Necroview/Autopsy/Gravestone still updating for players who died in the current meeting
- Vote are not being refunded on role use
- Other players can't see cyber