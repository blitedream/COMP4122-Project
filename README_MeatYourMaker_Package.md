# Kitchen Rumble — Meat Your Maker

## Open the projects

Extract the ZIP to a local folder. Keep the top-level folders together.
Add the **COMP4122-DeepSeek** folder to Unity Hub and open it with Unity **6000.3.10f1**.
Open `Assets/KitchenRumble/1.unity` for the main game scene. A second scene, `KitchenRumble.unity`, is in the same folder.
Unity restores dependencies on first import, including Recorder 5.1.8. The package includes Assets and their .meta files, Packages, ProjectSettings, code, docs and credits. Unity caches and transient capture commands are excluded.

**Opening_Unity_Project** is the supplied opening source project. Open it separately and use its own ProjectVersion.txt (m_EditorVersion: 6000.3.10f1).
The original ZIP is also preserved under Opening_Source_Archive.
The opening reference video and key frames are in TrailerShots/MeatYourMaker/Opening_Reference.
The opening and G01 callback use the green refrigerator. Use the supplied source project to match its camera, doors, background and lighting. The separate red oven is used for cooking during gameplay.

## Capture tools

Unity-side tools are under COMP4122-DeepSeek/Assets/KitchenTrailer.
Shot definitions (shots.json), Python helpers and prior tool versions are under TrailerShots/MeatYourMaker/RecordingTools.
The packaged C# tools resolve output relative to the Unity project. Some historic Python and PowerShell helpers retain machine-specific paths. Read and update those paths before running an older helper.
To run the director, create armed.txt and play.flag in RecordingTools with content 1, close the project editor, and launch the Unity executable with:
```text
Unity.exe -projectPath "<extracted folder>/COMP4122-DeepSeek" -executeMethod KitchenRumble.Trailer.EditorTools.TrailerBootstrap.Run -pvpSolo
```
Once runtime_status.txt reports EVT BOOTED, send a single SHOT command such as SHOT C04 in RecordingTools/command.txt. Wait for EVT DONE C04 before issuing the next command. The recorder writes to Clips_FinalWork. Copy your accepted takes to a separate folder. Use F06 last in a session since it ends the match. Remove the opt-in flags after recording.

## Video inventory

- `TrailerShots/MeatYourMaker` — 1 MP4
- `TrailerShots/MeatYourMaker/Clips` — 46 MP4
- `TrailerShots/MeatYourMaker/Clips_FinalRecording` — 46 MP4
- `TrailerShots/MeatYourMaker/Clips_FinalWork` — 114 MP4
- `TrailerShots/MeatYourMaker/Clips_ReRecord` — 14 MP4
- `TrailerShots/MeatYourMaker/Clips_Take02` — 46 MP4
- `TrailerShots/MeatYourMaker/Clips_Take03` — 46 MP4
- `TrailerShots/MeatYourMaker/Clips_Take04` — 45 MP4
- `TrailerShots/MeatYourMaker/Clips_Take05` — 45 MP4
- `TrailerShots/MeatYourMaker/Opening_Reference` — 1 MP4
- `TrailerShots/MeatYourMaker/Segments_Edited` — 8 MP4
- `TrailerShots/MeatYourMaker/Segments_Edited/TitleCards` — 7 MP4

Start with Clips_FinalRecording for individual deliveries, ShotAudit_Final.csv for recorded review status, and MeatYourMaker_FullTrailer_Final.mp4 for the assembled version already present on disk. Segments_Edited contains the existing edited sections and title cards. Take folders and Clips_FinalWork preserve previous recordings, retries and work in progress. Their presence does not imply approval.

FILE_LIST.tsv lists the packed files and original sizes. DownloadedAssets retains the source model archives, textures and attribution notes. Refer to the included credits when reusing assets.
