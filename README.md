# Deployment 6767

Deployment 6767 is a single-player, top-down action roguelike built around fast-paced combat and flexible weapon development. Players fight through procedurally generated rooms against hostile robots, concluding with a boss at the end of each stage.

![Deployment 6767 animated title screen](docs/media/intro.gif)

[![Download for Windows](https://img.shields.io/badge/Download_for_Windows-0078D4?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/Chadrick-Liang/Deployment-6767/releases/latest/download/Deployment6767-Windows.zip)

### Context

Unit Alpha wakes up with no memory. The facility's Director promises to release you from duty once you clear the malfunctioning robots.

Choose a wrench or a nail gun in the lobby, fight through unknown rooms and recover memories that reveals the truth about the facility. Level up during a run to combine skills, then spend recovered RAM in the lobby on permanent upgrades.

![Unit Alpha deploys from the lobby and enters combat with the nail gun](docs/media/gameplay.gif)

## Play

**Windows build**: Download the Windows ZIP from the GitHub Release. Extract the entire archive and launch the game executable `Deployment 6767.exe` alongside `Deployment 6767_Data`, `UnityPlayer.dll` and the other extracted files.

**From source** · Install [Git LFS](https://git-lfs.com/) and Unity Editor **6000.3.24f1** through Unity Hub.

1. Run `git lfs install`, then clone this repository using the URL under **Code**.
2. Inside the cloned folder, run `git lfs pull` to download the game assets.
3. In Unity Hub, add the folder containing `Assets`, `Packages` and `ProjectSettings`. Open it and let Unity finish importing.
4. Open [MainMenu.unity](Assets/Scenes/Main/MainMenu.unity) and press **Play**. In the lobby, approach the deployment station and press **E**.

| Input | Action |
| --- | --- |
| W A S D | Move |
| Mouse | Aim |
| Left click | Swing the wrench or hold to fire the nail gun |
| Right click | Use the equipped weapon's special attack |
| Space | Dash |
| E | Interact in the lobby |
| Esc | Pause or resume gameplay |

## My contributions 

### Directional melee and wrench skills

Melee attacks follow the cursor independently of movement, so players can swing at enemies while retreating. The wrench's position and rotation are interpolated through the wind-up, strike and recovery to keep the swing consistent in every direction.

![Unit Alpha swings the wrench at a group of robots](docs/media/combat.gif)

**Dual Wrench** mirrors the second swing to form an X-shaped slash. Throwing one wrench leaves the other available for single swings until the projectile returns.

**Electric Wrench** adds damage and stun effects as it levels up. Each level's values are stored in a Unity asset so they can be tuned in the Inspector. Combining level 3 Electric Wrench with Dual Wrench increases attack speed, whichever skill the player picks up first.

[Wrench motion](Assets/Scripts/Weapon/WeaponSwing.cs) · [Attack controller](Assets/Scripts/Weapon/WeaponAttackController.cs) · [Electric Wrench](Assets/Scripts/Skills/Skills%20SO%20Scripts/ElectricWrenchSkill.cs) · [Skill manager](Assets/Scripts/Skills/PlayerSkillManager.cs)

### Cutscenes and deployment flow

Narrative progression is integrated into the gameplay loop, with different cutscenes triggered according to player progression and collected memories.

![The Director identifies Unit Alpha during the opening briefing](docs/media/cutscene.gif)

Voice lines for the Director and the facility system were experimented on and generated with [Chatterbox](https://github.com/resemble-ai/chatterbox) and [IndexTTS](https://github.com/index-tts/index-tts), then processed and integrated into the cutscenes in Unity.

Cutscenes were developed in Unity using a dialogue-driven sequencing system that coordinates voice acting, subtitles, sprite animations and environmental effects. Unity coroutines allow multiple visual and audio sequences to run concurrently, with dialogue progression tied to voice clip playback.

By default, the next line begins when the voice clip finishes. Players can also advance one line at a time or skip the entire cutscene.

[Intro sequence](Assets/Cutscenes/Intro/Scripts/IntroCutsceneController.cs) · [Boss room exit](Assets/Scripts/Level/BossRoomExit.cs) · [Confrontation](Assets/Cutscenes/Confrontation/Scripts/ConfrontationCutsceneController.cs) · [Release sequence](Assets/Cutscenes/Release/Scripts/ReleaseCutsceneController.cs)

### Character design, animation and encounters

Character design work covers Unit Alpha and approximately half of the enemy mobs.

Player and boss animations were assembled from sprite sheets and linked in Unity's Animator. Movement speed controls the transition between idle and running, while gameplay events trigger attacks, teleportation and death.

![Unit Alpha enters the arena and faces Iron Condor](docs/media/boss.gif)

[Player Animator](Assets/Animations/Player/Player.controller) · [Player animation script](Assets/Scripts/Player/PlayerAnimationController.cs) · [Boss Animator](Assets/Animation/Boss1/ReactorMech/Boss1_ReactorMech.controller) · [Dash attack](Assets/Scripts/Bosses/Boss1/DashAttack.cs) · [Room controller](Assets/Scripts/Level/RoomController.cs)

## How the game works

These systems were developed across the team.

| System | Implementation |
| --- | --- |
| [Procedural generation](Assets/Scripts/Level/LevelGeneration.cs) | A seed determines the room layout and which prefabs fill it. Each [room encounter](Assets/Scripts/Level/RoomEncounter.cs) manages combat within that room. |
| [Enemy distribution](Assets/Scripts/Level/EnemySpawner.cs) | Each stage has an XP budget shared across regular rooms. Spawn weights influence which enemies appear, and tougher enemies can be restricted to rooms farther from the start. |
| [Skill selection](Assets/Scripts/Skills/Skills%20UI%20Scripts/SkillSelectionUI.cs) | Each level-up offers a random selection of player skills and upgrades for the equipped weapon. The selection excludes duplicates and skills already at their maximum level. |
| [Boss AI](Assets/Scripts/Bosses/Core/BossController.cs) | Bosses change phases at health thresholds. Each phase has a pool of attacks, and the boss uses weighted selection to choose among those off cooldown, avoiding repeats when possible. |
| [Run progression](Assets/Scripts/Level/CurrentRun.cs) | The equipped weapon, XP, level and acquired skills carry over between stages of a run. |
| [Persistent progression](Assets/Scripts/Manager/SaveManager.cs) | A local JSON save preserves RAM, permanent lobby upgrades and unlocked colours between runs. |
| [Narrative progression](Assets/Scripts/Level/BossRoomExit.cs) | The number of completed deployments and [recovered memories](Assets/Scripts/Memories/MemoryCollection.cs) determine which story sequences play between stages. |

For a detailed breakdown of the game design, refer to the [Game Design Document (PDF)](Game_Design_Document.pdf).

## Team

Chadrick Liang | Narrative lead & Game Developer (Skill Mechanics)

Iris Chan Hui Qi | VFX, SFX & UI

Ojasvi Ranee Nundah | Game Developer (Game Mechanics)

Tay Wen Kai | Game Developer (Map generation & Boss Mechanics)

Ryan Teo | Game Developer (Mob & Boss Mechanics)

Skipper Smahon | SFX, VA & player control
