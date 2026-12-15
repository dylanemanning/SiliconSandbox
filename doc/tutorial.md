# Tutorial: SiliconSandbox

## Overview
- SiliconSandbox is a 3D block placing game, similar to Minecraft, where you can build logic circuits to better understand how they function.
- In this tutorial, you will build a very simple circuit with two Constant Signals, an AND gate, and an LED. After this tutorial, you will have all the knowledge you need about the game to build your own circuits of your choosing.
- Approximate time to completion: 5-10 minutes
- The game also has an interactive tutorial that teaches every control. See [In-game tutorial](#in-game-tutorial) below.

## Prerequisites
- Computer: Windows (x86_64) or MacOS
- Download the game here: https://juiceboxjunkie.itch.io/silicon-sandbox
- Computer mouse is strongly recommended
- No circuit knowledge required (but would be very useful)

## Setup / Installation

### Windows
1. Download the zip file here: https://juiceboxjunkie.itch.io/silicon-sandbox
2. Unzip the file by right clicking on it and selecting "Extract All...".
3. Click on "Silicon Sandbox.exe" to open the game.

### MacOS
1. Download the zip file here: https://juiceboxjunkie.itch.io/silicon-sandbox
2. Unzip the file by double clicking on it. Then open the newly created folder.
3. Double click on "Silicon Sandbox" to open the game.

### Controls at a glance
These are the default controls. You can change most of them in the pause menu under Settings > Controls.

| Action | Button |
|---|---|
| Move forward | 'W' |
| Move backward | 'S' |
| Move left | 'A' |
| Move right | 'D' |
| Look around | mouse |
| Jump | 'Space' |
| Start or stop flying | double tap 'Space' |
| Fly up / fly down | hold 'Space' / hold 'Left Shift' |
| Change flying speed | hold 'Ctrl' and scroll the mouse wheel |
| Sprint | hold 'Left Ctrl' while moving forward |
| Crouch | hold 'Left Shift' |
| Open or close the inventory | 'E' |
| Select hotbar slot | '1-9' or scroll the mouse wheel |
| Place block | 'Right Click' |
| Break block | hold 'Left Click' |
| Switch a Constant Signal on or off | 'Right Click' on it |
| Place a block against a Constant Signal | 'Left Shift' + 'Right Click' |
| Connect a wire | with Wire selected, 'Right Click' a pin, then 'Right Click' another pin |
| Connect a wire to a Constant Signal | with Wire selected, hold 'Left Shift' and 'Right Click' its front or back face |
| Place a straight row of wire | with Wire selected, hold 'R' and sweep along the row |
| Delete a wire run | 'T' while looking at the wire |
| Cancel a wire you have started | 'Esc' or 'Left Click' |
| Open pause menu | 'Esc' |

## In-game tutorial
Select "Tutorial" on the main menu to open a practice world with a step-by-step guide in the top-left corner of the screen. It walks you through moving, flying, the hotbar and inventory, placing and breaking blocks, Constant Signals, LEDs, wires, every logic gate, the Clock, the Packaging wand, and the pause menu.

- Each step moves on by itself once you do what it asks.
- Press 'Enter' to continue past an information step or to skip a step, and 'Backspace' to go back one step.
- A row of all eight logic gates is already built in front of you. Each gate has switches on its inputs and an LED on its output, and a sign above it explains when its output is on.
- The tutorial world starts fresh every time you open it, so nothing you build there is kept.

## First Workflow: Build Your First Circuit

### Step 1: Create a new world
1. Select "Play", then "New Project".
2. Name your new world in the text box and press "Start".

### Step 2: Look around and move
1. Move your mouse to look around and press the 'W', 'A', 'S', 'D' keys to move.

### Step 3: Choose components from the hotbar and inventory
1. Press keys 1-9 to select items from your nine hotbar slots at the bottom of your screen.
2. Press 'E' to open your inventory.
3. Hover over any item in the inventory and press a key 1-9 to move it to the hotbar slot at the number you press. You can also double click an item to put it in the selected slot, 'Shift' + 'Left Click' it to put it in the first empty slot, or drag it onto a slot.
4. To gather the items needed for this tutorial:
    - Hover over the Constant Signal block and press 1.
    - Hover over the Wire and press 2.
    - Hover over the AND gate block and press 3.
    - Hover over the LED block and press 4.
5. Press 'E' or 'Esc' to exit the inventory.

### Step 4: Place two Constant Signals
1. Press '1' to select the Constant Signal block.
2. Look at the ground in front of you and press 'Right Click' to place the block. Circuit blocks face the direction you are looking when you place them.
3. Move to the right with the 'D' key and then place a second Constant Signal block to the right of the first one by pressing 'Right Click' again.
4. If you misplace a block, you can break it by looking at it and holding 'Left Click'.

### Step 5: Place an AND gate
1. Press '3' to select the AND gate block.
2. A Constant Signal sends its signal out of the small cylinder pins on its front and back faces. Stand in front of the pins and look in the opposite direction of them.
3. Look at the ground a few blocks in front of you and press 'Right Click' to place the AND gate block. The gate's two input pins are on its back, facing your Constant Signals.

### Step 6: Connect the parts with wires
1. Press '2' to select the Wire.
2. Look at one of the pins on one of the Constant Signal blocks you placed, hold 'Left Shift' and press 'Right Click'. The face of the block will highlight to signify that you selected it.
    - 'Right Click' on its own would switch the Constant Signal on or off instead, because 'Right Click' is also the control that flips it. Holding 'Left Shift' tells the game you are connecting a wire. Other blocks, such as gates and LEDs, don't need 'Left Shift'.
3. Let go of 'Left Shift', turn around and press 'Right Click' a second time on one of the input pins of the AND gate block (there are two input pins on its back). The wire finds its own path between the two pins.
4. Repeat steps 2 and 3 for the second Constant Signal block and the second AND gate pin.

### Step 7: Place an LED and wire it to the gate output
1. Press '4' to select the LED block.
2. Now go to the front of the AND gate block, opposite of where you connected the wires. There will be a third pin on that side. This pin is the output pin for the AND gate.
3. Stand in front of the pin and look in the opposite direction, then look at the ground a few blocks in front of you and press 'Right Click' to place the LED block.
4. Press '2' to select the Wire.
5. Look at the output pin on the AND gate block that you are standing in front of and press 'Right Click'. The face of the block will highlight to signify that you selected it.
6. Turn around and press 'Right Click' a second time on the LED block to connect it with a wire.

### Step 8: Toggle the Constant Signals and watch the LED
1. Look at one of the Constant Signal blocks and press 'Right Click' to switch it to the 'On' position (its top shows 1).
2. Toggle the Constant Signal blocks in each of the four combinations shown in the "Expected Results" table below these instructions.
3. Observe the LED turning on or off depending on the combination shown in the "Expected Results" table.

### Step 9: Save and exit
1. Press 'Esc' to enter the pause menu.
2. Select "Save & Exit" to exit the world.
3. Select "Quit" on the main menu of the game to close the game window.

## Expected Results
You may toggle each of the Constant Signal blocks individually to observe the following results.

| Right Constant Signal | Left Constant Signal | LED |
|---|---|---|
| Off | Off | Off |
| Off | On | Off |
| On | Off | Off |
| On | On | On |

## Troubleshooting

| Problem | What to try |
|---|---|
| The app will not open (MacOS security warning) | Open the Apple menu () > System Settings and select Privacy & Security in the sidebar. Scroll down to the Security section. Click Open Anyway next to the blocked app message (this option stays available for about an hour after the blocked attempt). Enter your Mac login/administrator password and click OK. |
| A component will not place | Their may be another block in the way, or you are physically standing in the location that you are trying to select. Try moving to a different location and placing again. |
| A block is misplaced | Break the block by holding 'Left Click'. |
| Right Click switches a Constant Signal instead of placing a block next to it | Hold 'Left Shift' while you press 'Right Click'. |
| A wire shows the error color | This indicates that the wire is being powered by two separate sources or output pins. This is not allowed because if one source or pin is off while another is on, the wire will not know which signal to obey. You must connect each source or output pin to a separate pin logic gate block (either an OR or AND depending on the logic you are attempting to implement) and use the output of that logic gate as your wire. |

## GenAI Usage Statement
GenAI was used to generate the formatting for this markdown file, but the content was written manually. Claude Code (Claude Opus 5.5) later updated the controls table, the block names, the toggle and break controls, and the Save & Exit button name to match the current game, and wrote the In-game tutorial section.
