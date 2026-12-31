# Player mesh

Run `python3 tools/player/convert.py` from the project root to rebuild [player.json](../../Assets/models/ricochet/player.json). The converter uses the Python standard library. Open `source/Player (Male).obj` with its adjacent MTL to inspect the rest pose. The MTL links to [the seven supplied PNGs](../../Assets/materials/players/ricochet/).

The converter keeps all 2,560 triangles, changes the axes to Z up and X forward, and scales the player to 74 units. Every vertex stores position, normal, UV, two bone indices and the weight of the second bone. The OBJ has no skeleton, so `skin()` estimates weights from positions in the T-pose. The head moves separately from the neck cap. The three chrome surfaces use a static sphere projection because each has only one source UV.

## Credits

The model and seven textures are from Valve’s *Ricochet*. The project owner provided the [Player (Male) export from The Models Resource](https://models.spriters-resource.com/pc_computer/ricochet/) and confirmed permission to publish the model and textures here. The OBJ identifies MilkShape 3D as the exporter. The rig, weight estimates, poses and uniform colour controls are additions for Re:Ricochet.
