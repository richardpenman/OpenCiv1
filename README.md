# OpenCiv1 (this fork)

This repository is a fork of OpenCiv1. **The original project is on Codeberg: <https://codeberg.org/rhorvat/OpenCivOne>.**
The rest of this README is the original project's.

In this fork:

- a browser version (WebAssembly), published at <https://richardpenman.github.io/OpenCiv1/> after every commit to master that passes the tests;
- downloads for Windows, macOS and Linux, built after every such commit: [latest release](https://github.com/richardpenman/OpenCiv1/releases/tag/latest);
- unit tests (`tests/OpenCiv1.Tests`) and a game test suite (`tests/GameSuite`) that run before changes are merged;
- replacement pictures and texts, so the game can run without the original files.

The original game's files are optional: they are not needed to build the game or to play it, and none are in this repository. Without them the game uses the replacement pictures and texts; it needs at least the replacement map, unit and terrain pictures, and any other picture that is missing is shown as a black box. With the original files, the game plays as close to the original as possible.

To play with the original graphics, you need your own copy of the original game:

- downloads: press "Original graphics" on the title screen. OpenCiv1 looks for the game in the usual places, or you choose its folder or a zip of it. It keeps a copy of the files it needs, in `Games/OpenCiv1/Original` in your home folder;
- browser version: press "Original graphics" on the title screen and choose the game's folder or a zip of it, or drop one on the page. The files stay in your browser and are not uploaded.

Game, Preferences, Classic Graphics then changes between the original and the new pictures at any time.

# Important Project Participation Rules

<p>All participants must agree to the
<a href="https://codeberg.org/rhorvat/OpenCivOne/src/branch/master/CONTRIBUTING/code_of_conduct.md">Code of Conduct</a>
and
<a href="https://codeberg.org/rhorvat/OpenCivOne/src/branch/master/CONTRIBUTING/AI_policy.md">AI policy</a>
before submitting any Issues or Pull Requests.</p>
<p><b>Please note:</b> Not all participants in this project are native speakers of English.
If you perceive any response as insulting or derogatory, please let the author know so they
can adjust their approach in accordance with the aforementioned Code of Conduct.</p>
<p>Publishing private information disclosed in the Issues section &mdash; such as personal contact details,
excerpts from private correspondence, or content from access-restricted threads &mdash;
without the explicit permission of all affected parties will be treated as an invasion
of privacy. This offense may result in enforcement up to and including a permanent ban, in accordance with the aforementioned Code of Conduct.</p>
<p>Arguing in bad faith, repeatedly asserting claims without supporting evidence, being disrespectful of differing opinions,
viewpoints, and experiences of the other participants will also be
treated as inappropriate behavior that may result in enforcement up to and including a permanent ban,
in accordance with the aforementioned Code of Conduct.</p>
<p>The project leaders reserve the right, as stated in the aforementioned Code of Conduct, to remove, edit,
or reject comments, commits, code, wiki edits, Issues, and other contributions that are not aligned with it,
and will communicate reasons for moderation decisions when appropriate.</p>

## About the project

<p>OpenCiv1 (OpenCivOne) project is a Free and Open Source (<a href="https://www.gnu.org/philosophy/free-sw.html" target="_blank_">FOSS</a>) preservation effort and rewrite of the iconic <a href="https://en.wikipedia.org/wiki/Civilization_(video_game)" target="_blank">Civilization game</a> designed by Sid Meier and Bruce Shelley in year 1991.</p>
<p>If you like games, and want to preserve our gaming heritage, please support: <a href="https://www.stopkillinggames.com/en" target="_blank">The Stop Killing Games Campaign</a></p>
<p><b>The final source code for the game, according to the sources from MicroProse Software, Inc. is lost forever.</b> The only copy that remains is the game prototype source code on Sid Meier's own IBM PC on which he designed the game (<a href="https://www.youtube.com/watch?v=XwUM33VJRbY" target="_blank">Video in which Sid Meier talks about his IBM PCs</a>).
<ul>
<li>The OpenCiv1 uses .NET 8 and Avalonia UI framework and is OS independent. It is currently compatible with desktops: Windows, Linux and MacOSX.</li>
<p align="center">
<img src="src/Resources/Screenshots/Windows.png" alt="Windows OS" width="260" />
<img src="src/Resources/Screenshots/Linux.png" alt="Linux OS" width="260" />
<img src="src/Resources/Screenshots/MacOSX.png" alt="MacOSX OS" width="260" /></p>
<li>The game logic is <b>Based on Original 1991 DOS Civilization game version 475.05</b>.</li>
<li>The game is still very popular and easy to play. But the obsolescence of DOS or Windows 16-bit platform and the bugs that have never been fixed are hindering the popularity of the game.</li>
<li>The OpenCiv1 project in not affiliated or sponsored by Civilization Fanatics' Center,
Microprose, Firaxis Games or Take-Two Interactive Software.</li>
</ul>

## What this project is and what it isn't

<p><b>This project was never intended to be an exact replica (with bugs) of the original Civilization game.</b> The goal is to preserve the spirit of the original &mdash; its pace, its systems, its overall feel &mdash; while addressing issues that have accumulated over the years and making deliberate design decisions where we believe the original fell short. Aiming at making the game modern, modular, and extensible with better graphics and audio.</p>
<p>As a result, we've introduced bug fixes and gameplay adjustments that won't be to everyone's taste. Some of these changes address long-standing problems. Others are intentional departures from the original design, made with full awareness that they diverge from how the game once behaved.</p>
<p><b>If you are seeking a completely faithful replica of the game, this project may not be the right fit for you.</b></p>
<p>If, on the other hand, you're open to a version that keeps the spirit of the original while smoothing out some of its rougher edges, you're very much in the right place.</p>

## Project reviews

<ul>
<li><a href="https://gigazine.net/gsc_news/en/20240129-openciv1/" target="_blank">OpenCiv1 is a project that disassembles the first 'Civilization' and makes it open source</a>, by logu_ii (from Jan 29, 2024)</li>
<li><a href="https://thepixelspulse.com/posts/openciv1-rewrite-modernizing-civilization-1/" target="_blank">OpenCiv1 Rewrite: A Blueprint for Modernizing Civilization 1</a>, by gaming-insider (from March 28, 2026)</li>
<li><a href="https://github.com/yo-yo-yo-jbo/civ_ace/" target="_blank">Civilization 1 arbitrary code execution - A fun weekend project on how to hack Civilization 1 PIC files.</a>, by <a href="https://jonathanbaror.com/" target="_blank">Jonathan Bar Or</a> (Security Researcher, Hacker and Public Speaker)</li>
<li><a href="https://www.thestackstories.com/blog/openciv1" target="_blank">OpenCiv1 - Explore OpenCiv1, an open-source rewrite of the classic Civ1, part of the legendary Sid Meier's Civilization series</a>, by William Clark on March 28, 2026</li>
</ul>

## Copyright considerations

<p>The sole purpose of this preservation project is to provide a Free and Open Source (FOSS) code and resources to the game which is considered abandoned for at least 30 years since in that time the publishing company and/or its successor(s) that released the original game did not provide any updates or support and the successor publishing company is not selling that particular game for a least 20 years.</p>
What this project will not do:
<ul>
<li>Copy any of the original game source code or it's executable code,</li>
<li>Copy any of it's copyrighted assets (graphics, music, etc.),</li>
<li>Copy or use any of the protected trademarks,</li>
<li>Associate itself with any of the companies that sell games.</li>
</ul>

<p><b>The available source code and resources are not a full working copy of the game.</b>
<b>To run OpenCiv1 you are legally required to own your own copy of the Original game.</b>
<b>This is the reason that not a single file from the Original game is included in this Repository as they are copyrighted.</b></p>

## Current status

<p><b>The game is in working state</b>, but you have to legally own the Original game (the .txt, .pic and .pal files have to be present).</p>
<p>The part of the game assembly code is emulated with Virtual CPU, and the rest of the code has been rewritten from scratch until all of the code is replaced with new copyright free code.
The other resources (like graphics, music and text) will also be completely replaced with copyright free resources before publishing the complete game.</p>

## How to Contribute to this project

<p><b>Important!</b> Before you write any bugfix, patch and submit any Pull Request, please, create an Issue first so
you can communicate with project leaders and explain what would you like to do, so they can review you request, guide you, and suggest
how you can contribute to this project in the best way.
Otherwise, we reserve the right to reject any contribution in accordance with the aforementioned Code of Conduct.</p>
<p>Anyone can contribute to this repository in accordance with these
<a href="https://codeberg.org/rhorvat/OpenCivOne/src/branch/master/CONTRIBUTING/CONTRIBUTING.md">Contributing guidelines</a>,
<a href="https://codeberg.org/rhorvat/OpenCivOne/src/branch/master/CONTRIBUTING/AI_policy.md">AI policy</a>,
and <a href="https://codeberg.org/rhorvat/OpenCivOne/src/branch/master/CONTRIBUTING/code_of_conduct.md">Code of Conduct</a>.</p>
<p><b>The more detailed current project <a href="https://codeberg.org/rhorvat/OpenCivOne/src/branch/master/CONTRIBUTING/roadmap.md">roadmap is here</a>.</b></p>
Currently, you can contribute to this repository in one of the following ways:
<ul>
<li>By testing the game functionality and submitting Issues,</li>
<li>By rewriting the part(s) of the code from pseudo assembly language to native C# language,</li>
<li>By designing parts of a 'Default' Visual and Audio theme (which must preserve Original game appearance and feel as much as possible, SVG and MIDI/SoundFonts would be the best),</li>
<li>By designing parts of a 'Custom' Visual and Audio theme(s) (SVG and MIDI/SoundFonts would be the best).</li>
</ul>

## Project milestones

<p>The goal is to completely rewrite the code and fix the bugs (first stage), and port the code to a modern platform (second stage).</p>
<p><b>The more detailed current project <a href="https://codeberg.org/rhorvat/OpenCivOne/src/branch/master/CONTRIBUTING/roadmap.md">roadmap is here</a>.</b></p>

### Milestones for a first stage

<ul>
<li>Reaching the initial playability of the game (passed),</li>
<li>Rewrite of the game code, functionalities and features (rewrite finished, code cleanup in progress),</li>
<li>Test game functionalities for game fidelity and bugs,</li>
<li>Archive the game code.</li>
</ul>

### Planned milestones for a second stage

<b>What will change in the new version:</b>
<ul>
<li>Porting to JS (or equivalent) + CSS + HTML web application which works online as well as offline (Online gaming, Multiplayer, etc.),</li>
<li>HQ Graphics (the new graphics will be as close as possible to the spirit of the original version),</li>
<li>HQ Audio (the new Audio will be as close as possible to the spirit of the original version),</li>
<li>Some text where appropriate,</li>
<li>Design (Map zoom functionality, some small updates, also some dialogues will be slightly different),</li>
<li>Multilanguage capability,</li>
<li>Multiplayer capability,</li>
<li>Cheat capability,</li>
<li>Plugin capability (can override rules, graphics and music/sounds).</li>
</ul>
<b>What will stay the same:</b>
<ul>
<li>Game rules and logic (except for established bugs),</li>
<li>Overall look and feel of the game.</li>
</ul>

## Frequently asked questions

<p><b>Q:</b> Why did you use C#, instead of C and x86 assembly in which the Original game is written?</p>
<b>A:</b> I have chosen C# because it's platform independent, secure, flexible, managed, popular, modern and API rich language.

***
<p><b>Q:</b> Why this rewrite takes so long?</p>
<p><b>A:</b> This rewrite takes so long because the code is not simply copied (like when, for example, decompiled) which produces derivative work. <b>The code is completely rewritten using creative process which of course takes time to complete and which (when completed) does not produce a derivative work.</b></p>
<p><b>To give you a perspective of the scope of the project there is an <u>excruciating &#x7E;140,000 lines of assembly instructions</u>.</b></p>

***
<p><b>Q:</b> Why does the OpenCiv1 differs, in some aspects, from the Original game?</p>
<b>A:</b> There are numerous reasons:
<ul>
<li>Simply replicating all of the functionality to skip the DOSBox emulation to be able to run the game is not a good enough reason (for me) to start a project of this magnitude.</li>
<li>Copying the game Code, Functionality, Graphics and Audio would be considered a Copyright violation and that is prohibited by current Copyright laws.</li>
<li>To make the OpenCiv1 available to anyone who wishes to play the game, and that means Copyright free Code, Graphics and Audio.</li>
<li>To add additional functionalities (features) to the game (like online gaming, scalable HQ Graphics, HQ Audio, plugins, etc.).</li>
<li>To make OpenCiv1 platform independent, popular, appealing and easy to play, to the older, as well as to the younger public, as was Original game popular back in the day.</li>
</ul>

***
<p><b>Q:</b> Will OpenCiv1 source code be identical to the Original game source code?</p>
<p><b>A:</b> No. The OpenCiv1 source code does not contain any of the original source code.
The rewritten code performs the same function (as the original code does), but the code is completely different and under MIT license.
MicroProse and its successors never released the original source code which remains protected under copyright laws to this day.</p>

***
<p><b>Q:</b> Does that mean that the OpenCiv1 will be completely different from Original game, like, for example FreeCiv?</p>
<b>A:</b> Absolutely not, the goal is to keep all of the original rules and functionalities, as well as much as possible of the original Visual and Audio appearance.

***
<p><b>Q:</b> You know that Civilization 7 will be published soon, doesn't that make First Civilization game in the series completely obsolete?</p>
<b>A:</b> Based on some stats, many people think that the first Civilization game offers as much fun as the other sequels do.

***
<p><b>Q:</b> Are there any additional or different keyboard shortcuts (apart from the default ones)?</p>
<b>A:</b> Yes, these are additional keyboard shortcuts that you can use during the game:
<ul>
<li>Alt + D - Enable / Disable the <b>Debug mode</b> (previously, Shift-56) (You can access the same option in game menu: Game -> Preferences)</li>
<li>Alt + F - Enable / Disable Fast mode (no animations, palette transitions and delays) (You can access the same option in game menu: Game -> Preferences)</li>
<li>Alt + 1 - Show / Hide Screen 1</li>
<li>Alt + 2 - Show / Hide Screen 2</li>
<li>Alt + 3 - Show / Hide Screen 3</li>
<li>You can't scroll the map with Shift + NumPad keys, instead use Shift + Navigation Keys (Up, Down, Left, Right, Home, End, PageUp and PageDown)</li>
</ul>

## Dependencies

<ul>
<li>.NET Core 8</li>
</ul>

## How to run the release version of OpenCiv1

<p>The files from the Release should be copied directly into installed and working Original game directory. The game can be run by running the OpenCiv1 executable.</p>

## How to compile the code (.NET Core 8 SDK required)

If you want to Debug (or Compile) the code with VSCodium, Visual Studio Code or Visual Studio Community Edition, it is assumed that:
<ul>
<li>For debugging purposes you have installed Original game at 'c:\Dos\Civ1\', or at '~/Dos/Civ1/' if you are using Linux (be careful of uppercase files!).
It is where its home directory resides (Images, palettes, text and save games are loaded/saved there, for now).</li>
</ul>
You can also compile with CLI method:
<ul>
<li>git clone https://codeberg.org/rhorvat/OpenCivOne (To clone a specific branch use: git clone -b [branch] https://codeberg.org/rhorvat/OpenCivOne)</li>
<li>cd OpenCivOne</li>
<li>dotnet build -c Debug</li>
</ul>

## Current screenshots of the OpenCiv1 game

<p align="center">
<img src="Documentation/Screenshots/title.jpg" alt="Title screen" width="400" />
<img src="Documentation/Screenshots/map-early.jpg" alt="The map of Earth in 2080 BC: the Zulus in southern Africa, with gold, gems, coal, game, horses, fish and an oasis; land out of sight is darker (fog of war)" width="400" />
<img src="Documentation/Screenshots/map-coast.jpg" alt="Europe in 1700 AD, in another game: Roman cities with railroads, farms and mines" width="400" />
<img src="Documentation/Screenshots/city-view.jpg" alt="City view: Rome in 1750 AD" width="400" />
<img src="Documentation/Screenshots/city.jpg" alt="City screen" width="400" />
<img src="Documentation/Screenshots/diplomacy.jpg" alt="A meeting with Ramesses of the Egyptians" width="400" />
<img src="Documentation/Screenshots/discovery.jpg" alt="A discovery: the Wheel" width="400" />
<img src="Documentation/Screenshots/palace.jpg" alt="The palace" width="400" />
</p>
