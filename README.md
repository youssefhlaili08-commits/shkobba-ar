# Shkobba AR — card recognition with the webcam

An augmented reality app made with **Unity 6** and **Vuforia Engine** (C#).
Hold a Shkobba card in front of the PC webcam: the app recognises it and shows a panel with its Tunisian name, its value in the game, what it can capture and the Chkobba scoring rules (Karta, Dinari, Haya, Barmila).

## How it works
- Image targets are built **at runtime** (no online target database).
- Place a card in the yellow frame and press a number key: the webcam frame is cropped, saved as a PNG in `Assets/Targets/Cards` and becomes a new target straight away. `Backspace` undoes the last capture.
- Saved captures are loaded again on every launch.
- The `VR Project` editor menu sets up the whole AR scene (AR camera + `ProductScanner`) in one click.

## Cards
7, Ace, Jack (Kawal Dinari), Queen (Moujira Dinari) and King (King Dinari) of diamonds.

## Run it
1. Open the project with Unity 6000.6 and import Vuforia Engine if it is missing.
2. Put your own Vuforia license key in `Assets/Editor/VuforiaLicense.txt` (not included in this repo), then run **VR Project > 1 - Apply Vuforia License**.
3. Open `Assets/Scenes/SampleScene.unity`, press Play and show a card to the webcam.

Main script: `Assets/Scripts/ProductScanner.cs`.
