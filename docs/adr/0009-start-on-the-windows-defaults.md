# Start on the Windows default devices; the chosen ones last one run

At startup each Source is preselected on the current Windows default device (Multimedia role), whatever was chosen in a previous run. A device the user picks in a list holds for the rest of the run, Fallback and return to it during a Recording included, and is not saved: the settings file keeps only the destination folder. This reverses the brief's "Devices at startup" decision (§13.2), which remembered the last Input and Output by device ID and fell back to the defaults only when one was absent.

Remembering the last choice made Duettino quietly disagree with Windows: plug in a headset, Windows makes it the default and the call app follows, but Duettino stayed on the device of last time and the Recording captured the wrong thing, noticed only afterwards. The Windows default is where the user's sound already goes, so it is the device least likely to be wrong. Keeping the saved choice but ignoring it at startup was rejected as dead weight.

## Consequences

- At startup there is nothing chosen, so no Fallback and no Fallback notice: a Fallback only happens when the device chosen in this run goes away, idle or mid-Recording.
- Until the user picks a device, the list follows the Windows default as it moves, between Recordings too: recording on the preselected default doesn't make it the chosen one.
- A settings file from 0.1.x still loads: its `Input` and `Output` are ignored, and dropped the next time the folder is saved.
