# Metaball Lab

Interactive 3D implicit surfaces made in Unity 6000.0.84f1 using the Built-in Render Pipeline.

## Run

1. Add this directory as a project in Unity Hub.
2. Open `Assets/Scenes/MetaballLab.unity` and press Play. The demo starts with two moving field sources.

| Control | Action |
| --- | --- |
| Left/right arrow or slider | Lower or raise the isovalue |
| Space / Backspace | Add / remove a field source |
| P | Pause or resume movement |
| W | Switch between a shaded surface and mesh edges |
| M | Show or hide source centers |
| Left drag near a source | Move it in the camera plane |
| Right drag | Orbit the camera |
| R | Restore the initial configuration |

Lowering the isovalue expands the surface. As sources get closer, their fields can join into one surface.

## Implementation

`IsoSurface.cs` samples the sum of compact fields `max(0, 1 - distance²/radius²)³`. It divides each grid cell into six tetrahedra, interpolates edge crossings, and shares vertices between adjacent cells. A weighted field gradient provides continuous normals. The shaded and wireframe modes use the same crossings.

`MetaballDemo.cs` manages source motion, interaction, and mesh updates. `MetaballSurface.shader` shades the vertex colors and normals. `MetaballTools.cs` contains the scene setup and an editor verification entry point for separated/merged surfaces, threshold behavior, and wireframe topology.

