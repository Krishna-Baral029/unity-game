# Cycle-game

This is a single player bicycle riding game I made in unity ^0^ You basically just pick your bike from the menu and ride around a racing track built in the editor, no missions no leaderboard no multiplayer just vibes. The track is an oval loop with long straights gravel traps curbs tire barriers and a checkered start line so it lowkey feels like a real circuit even tho your just cruising solo :-)

The bike selection screen has this neon standard bike card with stat bars and a 3D preview that spins on its own which ate ngl ;-)^_^ Hit start and your on the track with a chase cam behind you. The whole flex is the animation stuff, wheels spin pedals crank and the chain actually moves with your speed. I spent way to long on the chain stuff and tbh when your pedaling fast it still goes hard :D

## Some Controls
W / Up Arrow: forward S / Down Arrow: brake / reverse A / D or Left / Right Arrow: turn Esc: unlock mouse so you can get cursor back left click: lock mouse again when your ready to ride F1: freecam/debug mode

## Assets
The cycle model is from fab.com, Cycle (bike) by Prohodskoi (https://www.fab.com/listings/e47d5cc9-77bd-4a24-8800-278dd615ad5f). I imported it into unity as a GLB through GLTFast. Chain links use Chain_Link_Full.glb, menu background is a custom sprite, and theres a tree prefab for scenery. The racing track itself is built in the editor. Unity side I used URP, TextMesh Pro, and GLTFast. No unity asset store stuff for this one :)

## Known Issues
The back button on bike selection just logs to console and does nothing :D I meant to wire it up but start worked so I moved on. My old readme mentions a speedometer but theres no HUD for it yet speed only exists in code not on screen. gameScene is basically empty if start loads it you get a ground plane and thats it sampleScene is the real playable scene. Also if Chain_Link_Full.glb isnt in your project folder you get warnings in console but the bike still rides fr ;)^_~

## Use Of AI
Claude helped me figure out the chain animation because moving 252 loose mesh pieces was giving cursed broken looking links and I was cooked. It recommended building a chain path with separate link prefabs instead and helped with the CycleChainAnimator script. RoadBuilder track generation and the bike selection UI layout also got help from Cursor when I was stuck on the 3D bike preview on the menu. Player movement lean and camera follow were mostly me tho. Other than that I've only used VS codes autocomplete in few cases :-D

## Extras
A gameplay of my cycle in third person.

![Screenshot](Uploads/thirdperson.png)

A gameplay of my cycle at freecam.

![Screenshot](Uploads/freecam.png)

Image of start/finish Line.

![Screenshot](Uploads/start-finish-line.png)
