==========================================================
  EXTRACTION ZONE - MAP & PROPS  -  v1.0
  Pixel art for extraction shooters and survival games  by Harning
==========================================================

Thank you for buying! All packs of the series share the same style and
the same 32 px grid: Map & Props, Weapons, Item Icons, UI & HUD.

FOLDERS
  Tilesets/mud_grass, mud_asphalt, mud_concrete   16 tiles each: lower = mud, upper = the other terrain
  Tilesets/water_mud                               16 tiles: lower = swamp water, upper = mud
  Tilesets/bunker_wall, house_wall                 25 tiles each: walls with a visible wall face
  Tilesets/*.json                                  tile rectangles + the terrain of each corner (NW, NE, SW, SE)
  Props/Outdoor (32), Props/Indoor (16)            single PNGs, trimmed
  Decals (57)                                      flat ground details - scatter them to break up the tile pattern
  Example/example_map.png                          example map built only with this pack

GROUND AUTO-TILING
Paint a corner grid. Every 32x32 tile stands for its four corners. All
ground sets share the same mud, so you can paint grass, asphalt and
concrete into the same mud map - just keep one mud corner between two
different terrains (each set only knows mud <-> itself).

WALLS
Corner values: u = wall, l = floor, t = floor directly below a wall corner
(shows the wall face). Before looking up a tile, turn every floor corner
with a wall corner right above it into "t". The bunker floor is the same
concrete as the outdoor concrete set, so bunker doors open seamlessly onto
the concrete yard.

Have fun on your raid!  -  Harning
