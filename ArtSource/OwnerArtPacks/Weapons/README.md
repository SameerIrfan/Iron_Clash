# Iron Clash • Approved 3D models

Open Model-Library.html offline to see the Blender renders. Click an individual design, then select Approved concept to compare it with the reference. The two-slot tab lists compatible visual studies. Some equipment sits at the back and may be hidden from the preview camera. Orbit the model in Blender to see it.

## Contents

- Blender contains eight Blender 5.2 files with packed textures. Use the scene selector to switch between 00 Original, the individual concept IDs and the Pair scenes. The original scene uses the game's existing detailed FBX with its original pieces. The approved Anvil scenes omit the existing WEAPON_Base and use the longer hammer in its place. No source robot file was overwritten.
- FBX contains 51 attachments at their robot's origin. Assembled contains 51 corresponding FBXs including the chassis. Choose one format for each fit to avoid overlapping meshes. The B suffix identifies the alternate front outlet on RoboRage and the larger exhaust on YardDog. AN-04 remains excluded.
- Layouts contains 136 combinations in Blender coordinates. Each JSON row lists the primary at its original transform and the secondary's 4 by 4 transformation matrix in row order. Use only one Anvil hammer and fulcrum, from hammer_source, at the original transform. Choose the matching Blender pair scene for an editable example. Same-type alternatives are mutually exclusive. A second part may be reversed, moved or resized to leave space for the other. These are art layouts and do not alter game rules.
- Mesh-checks.json contains the triangle counts and lower bounds measured after Blender FBX reimport.
- Textures contains the robot finish maps. For external FBX import, remap M_Primary to Blue.jpg or Enamel.jpg, M_Rubber to Tire.jpg and other metal and stripe slots to the matching filename without the M_ prefix. Use cyan and orange emission for M_Glow_Plasma and M_Glow_orange. FBX material rendering varies by importer. Use the packed Blender scenes for the reference finish and edge bevel modifiers.

## Geometry and rigging

Blender uses metres with Z up and forward along negative Y. FBX uses Y up and negative Z forward. The attachment root is in chassis space. SPIN_X and SPIN_Z name the Blender axle directions, MOVE_Hammer pivots at the fulcrum, and FX empties indicate effect positions. Chain links are modeled in a stationary pose. There are no action clips, physics joints, collision proxies or distance LODs in this art handoff.

The production geometry follows the existing robot proportions. Panel seams, blade exposure, housing depth and other details can differ from the generated illustrations. The rendered layouts show static poses. Fixed mount surfaces intentionally overlap bodywork. Check full movement, visibility, physics and performance before shipping. The game still uses its existing runtime assets. No gameplay code or Unity prefabs were changed.

