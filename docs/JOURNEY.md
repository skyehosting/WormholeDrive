# The journey: seamless through the wormhole

How a trip looks and sounds from the ship, from the drive firing to arriving, with no cut anywhere. Built first in the
preview (**Follow** in the dock) so it can be judged, then in the game. Times are the preview's; where the game differs it
says so.

## The idea in one line

The camera never cuts. Every change of scene happens **at the moment the camera itself crosses a mouth's plane**, and the
two scenes are built to be the same picture there, so there is no cut to hide.

## The five stretches

| | Stretch | Preview | Game | What you see |
|---|---|---|---|---|
| 1 | **Approach** | 0 – ~17 s | drive spool + opening (10 s) + run in | The entrance tears open 100 m ahead of the nose. The ship holds, then accelerates in at 100 m/s. |
| 2 | **Crossing in** | 5 s | 5 s | You are through. The hole you came in by is behind you, the stars of where you were in it, and it falls away and dwindles to a point. |
| 3 | **The tunnel** | 16 s | trip length (10 s per 1,000 km) | The ride: walls streaming past, lightning in the depths, the far light ahead. |
| 4 | **Exit ahead** | 5 s | last 5 s of the trip | A point of light ahead grows into the exit: new stars inside it, the rim round it, the walls near it lit by it, until it fills the view. |
| 5 | **Out** | ~16 s | until the camera is free | You burst out at 100 m/s. The camera lets the ship run on, turns, and you watch the exit give way behind you and its shock wave roll out. |

## 1. Approach

- **0 – 10 s, the drive fires.** The entrance opens on its usual 10 s cycle, 100 m ahead of the nose, sized to the ship
  (twice its diameter seen from the cockpit's forward). The ship holds station; a faint drift only.
- **Red, orange, blue.** It begins as dark energy: a blood-red tear that barely glows, with darkness bleeding out round it and
  putting out the stars behind. As it tears open it catches fire.
- **Orange means unsteady, blue means go.** It burns orange and settles to blue, in tongues licking round it, as
  the ring steadies: blue by the time it can be flown through. As it fails it goes back through violet to orange, and the
  bang itself is blue-white. Its light on ships and stations changes with it.
- **Its surface is like water.** One slow, endless swell spreads from the middle and gently bends what shows through the
  opening. The surface is the bottom of a bowl: at the ring the same waves climb over the torus and fade as they go round.
- **A ship breaks the surface.** As its nose touches, a second, stronger ripple spreads from the ship's middle, going in
  and coming out. Everyone nearby sees it (the server says when and where).
- **The bang, when it shuts,** also throws out huge waves of bent space, far past the blast, dragging the stars as they go.
- **~10.5 s, go.** It accelerates (30 m/s²) to 100 m/s and holds that speed through the mouth.
- **Cinematic camera:** an establishing shot from off the bow, wide, so the ship and the tear are in one frame, then it
  drifts round behind the ship and settles into the chase position as the ship starts to move. The chase camera lags a
  little as the ship accelerates (a spring, not a rigid arm), so the ship pulls away from you into the hole and you feel
  the thrust.
- **The nose goes in first.** Parts of the ship past the plane are inside the tunnel: from in front they show through the
  opening, hazed by its gas; from the side or behind they are simply gone. (The preview already does this.)

## 2. Crossing in (5 s)

**The crossing has no cut to hide.** As the camera comes up to the opening, what shows inside it turns from a funnel of gas
into the tunnel itself: the very one the ride shows, in the same place. So the frames either side of the plane are the
same picture.
- The rim sweeps out past the edges of the screen; as it goes by, a faint breath of its blue light comes in from them (barely there: nothing needs hiding), the field of view
  kicks wider by about 10° and eases back over a second, and there is a short shake.
- You go down the throat: the tunnel is drawn tight once more, and the ripples of the surface run on along its walls as
  faint rings of light and bent sky, standing to the mouth, so they rush past. The same on the way out, coming at you.

**Then, for 5 s, the hole behind you:**
- The tunnel is drawn around the camera as on the ride, with one difference: it has an end behind you, the entrance's
  plane. Through it you see the space you left (its own stars, the same sky as the approach), framed by the rim as seen
  from inside, a thin white-hot ring with the cloud body glowing round it, and the walls near it lit blue by it.
- It recedes: slowly at first (100 m/s), then faster and faster as the tunnel takes you, until it is a point of light
  and is gone. That acceleration is what sells "we have left".
- **Cinematic camera:** it swings round from behind the ship to off its bow, looking back past the ship at the shrinking
  hole (the ship in the foreground, silhouetted against where it came from), holds, and in the last second swings back
  behind the ship to look ahead, ready for the ride.
- **Cockpit and chase views:** they stay where they are; look back yourself with the mouse to watch it go.

**Why 5 s:** long enough to watch the hole shrink and register it, short enough not to drag; and it covers the game's
teleport (below).

## 3. The tunnel

A tube you can see out of. Its wall is a lens on the real sky: all of the skybox, not only what is on screen, is wrapped
round it, so it bends with the tunnel, swirls, and ripples as swells of bent space run past, like the space round the
mouths. It streams outwards from the way ahead, over the sides and in behind, the whole way, which is what says you are
moving; ahead it is a little brighter and bluer, behind redder. Round the outside hang soft clouds with the sky showing
between and through them, and a few faint streaks on the outermost layer only. Near a mouth the tunnel runs straight and
narrows to the rim, so the hole is always in view.

**What it holds.** The trip is cut into five-second stretches, and most hold something:
- *A bridge*: a strut of the same bent space grown from wall to wall, sky wrapped over it, its edges burning. The tunnel
  drifts so the ship goes over or under it.
- *Two bridges* crossing, one just behind the other.
- *A fork*: the tunnel splits, the two melting into each other round a smooth web. The ship is carried into one branch; the other lifts away overhead, shining, with a web of
  wall stretched between the two.

**It is flown, not just passed through.** The shader looks a second and a half along the route, turns the nose into where the
way leads, leans into the turn and levels out of it, with the small corrections of a hand on the stick: up to some 15
degrees, always smoothly. It is the tunnel that is turned round the ship: the ship itself never moves, and the pilot steers
none of it. Near a mouth it flies dead straight. Everyone aboard flies the same
route, made from the trip's own number (`Rules/TunnelRoute.cs`). They pass in silence under the tunnel's drone. A 1,000 km trip has one bridge;
the first fork comes on trips over about 16 seconds. Nothing stands in the last three seconds or so, when the exit is near.

Only the players in a tunnel see any of this: each player's own game draws it for them.

The ship is in it, lit only by the tunnel: blue-violet from the walls, bright edges where the glow catches the hull, light rippling down
the hull as bright gas streams past, lightning flaring across it. No sunlight.

## 4. Exit ahead (5 s)

The mirror of the crossing in:
- The tunnel gains an end ahead. It starts as a point at the end of the far light and grows: slowly, then faster, then
  filling the view. Through it: the destination's stars (a different sky from the one you left). Round it: the rim from
  inside; the walls near it brighten.
- Its surface ripples like the entrance's, the sky outside wavering in it, and the ship's nose sends its own ring over it.
- The nose reaches it first and goes through, out into the sunlight: from behind, you see the bow pass into the light ahead of you.
- **Cinematic camera:** chase position, low and close, so the hole grows round the ship.

## 5. Out

- The camera crosses the exit's plane: the same wash of blue, kick and shake, and the same picture either side of it.
- The ship bursts out as fast as it went in (100 m/s in the preview). The chase camera follows for a second and a half, then lets go
  (eases to a stop), so the ship runs on away from you; the camera turns to take in the exit behind.
- The exit holds a few seconds, then closes on its 10 s cycle and sends out its shock wave, with the ship small in the
  distance.

## Camera views

Chosen in the dock, in Follow and in the loop alike:

- **Cinematic** — one unbroken shot (Follow only; in the loop it is the slow orbit). A ship comes out of a portal, flies past
  the camera, which pans with it, and comes to rest. It opens the next portal in front of it, and the camera follows it in,
  through the tunnel and out, then turns and pulls back as that portal fails and blows. In the tunnel the camera rolls and
  swings a little with the route, so on screen it is the ship that banks and noses over and under the bridges.
- **Chase** — third person behind the ship. Drag to look round it, wheel to move in and out.
- **Bridge seats** — the ship's five control seats: captain's chair, helm left and right, bridge left and right. First
  person, with the bridge round you and the view out through its windows. Drag to look round.

Looking around never stops the journey; the view eases back to forward when you let go only in Cinematic.

The ship's windows are real glass: you see through them (a faint tint and a reflection at grazing angles), from outside
into the bridge and from the bridge out.

## Sound

- Approach: the mouth's own sounds, placed in the world (the opening, the horn, the hum), the ship's run in.
- The crossing: the deep pass sound at the instant, the mouth's hum dropping away behind you as the hole recedes, the
  tunnel's drone rising in its place.
- The tunnel: its drone, the undercurrent's thunder.
- Exit ahead: a long swell building as the light grows; at the crossing the pass sound again.
- Out: the exit's hum behind you, its closing and shock as usual.

## In the game

Built, and checked offline (tests/RulesTests/RideTests.cs flies whole trips through the plugin's own ride code, frame by
frame, from every seat). How it works round the server's two moves of the ship:

1. **The player's eyes decide, not the ship.** `RideView` (Game/Client) looks each frame at where the player's view is. The
   world changes round them exactly as their own view passes a mouth's plane, in a seat, standing, floating, or looking on
   from behind the ship. While the view is in a lane there is always a tunnel round it, told of a trip or not.
2. **In, bow first.** About a second before the nose arrives the server tells everyone aboard (`Boarding`). A pilot in the
   bow passes the plane first: the tunnel is drawn round them while the ship is still flying in for real. The server takes
   the ship into its lane once its stern is through, so onlookers see it sink in from nose to tail.
3. **In, from behind.** A view behind the ship is still outside when the ship is moved. The entrance is then drawn where it
   would be, falling back towards the view, until the view passes it.
4. **The tunnel's ends** (`Rules/Flight.cs`) fall away and come up as in the preview, in real metres, at the speeds the ship
   goes in and out at. The tunnel is a box that stands on the nearer end (FieldMesh.Tunnel), so the shader knows exactly
   where the eye is and nothing trembles as an end goes past. Through an end the game's own picture shows: stars, the bow.
5. **Out.** The exit is dead ahead when the server puts the ship at it, nose in the opening. The tunnel stays, now round the
   real exit, until the player's view is through; then the real exit mouth is behind them.
6. **Light.** In the tunnel the sun is turned off and the walls light the ship (`TunnelLight`); daylight comes back as an end
   nears. The flash and the kick wider are the preview's.

7. **The pull.** From the moment its nose is through, the server speeds a ship up along the axis to `PullSpeed`, its dampeners
   held (`Boarding.Draw`): it can't stall in the opening. It goes into its lane only `Doorway.Deep` past the plane, and is put
   back as deep behind the exit, where the mist hides it from onlookers; so it flies out instead of appearing in the opening.
8. **A hole, not a picture.** While a ship passes (`News.Passing`), whatever solid stands behind the opening is in the tunnel:
   the opening lets it show through (clear to those aboard, fading for others), the shroud (`FieldMesh.Shroud`) paints the sky
   over it from everywhere else, and from inside the tunnel's walls cover what is outside past the edge. The shader does it by
   the game's depth picture; the surfaces are drawn without a depth test for that reason.
   The game's flames, fires and smoke are see-through things of their own, with no depth, so the shroud can't cover them: the
   game only averages them with its sky, and over open sky the shroud draws nothing at all. Each one that hangs on a ship going
   through and has gone in is hidden on its own (`PassingEffects`, by `Rules/GoneIn.cs`), on that screen only, with its light and
   glare, and shown again as it comes out or is seen through the opening. Where on the ship each one hangs is noted as the game
   starts it (`EffectPlaces`, a hook on the game's one place for that), since the game keeps it only in its renderer. A ship
   `WhoPasses` takes out of the picture whole loses its effects the same way: the renderer draws them whether what they hang
   on is shown or not, and stops moving that along, so they would hang still where the ship was hidden.
   Glass is see-through as well, and mirrors the sky and the sun: averaged with the shroud's sky, the windows of what had gone in
   went on shining in empty space. While they go through, ships and people wear glass that is cut off at the opening, pixel by
   pixel, by the shroud's own rule: the game's shader states with a shader of ours (`CutGlass`, `WormholeGlass.hlsl`: the game's
   own file, taken in whole, with that one question asked first), put in place of the game's on just those models (`PassingGlass`)
   by the game's own means for that. So does the lit screen of a medical room, which the game itself puts on the block while it
   works (`DrawnModels`). It is told of the openings in world coordinates, through constants the renderer keeps once for all such
   glass: telling is dear and openings don't move, so it is told as somebody begins or ends to go through, and of what does change
   only in coarse steps (`Rules/GlassCut.cs`): how wide an opening is clear while it tears or shuts, and how far behind it all glass
   is theirs. That is as far as `WhoPasses` looks for anyone; but while somebody else is about there, who may go through an opening
   of their own, only as deep as they reach. Lamps that have gone in are put out (`PassingLights`), as their glare is laid over the
   finished picture. And what has gone in whole and is seen from nowhere isn't drawn at all (`PassingHull`, `GoneIn.Wholly`), block
   by block and armour by the 8 m piece: covered, it still stood in the depth picture, which the sun's glare and players' own
   ReShade effects go by. All of it on that screen only.
   Who goes through is told from who merely stands behind the opening by how they move (`Passer`); the player's own ship goes
   through where its own trip does, and at somebody else's opening it stands there like any other. While an opening holds open, its
   back and the ring's cloud hide only as deep as the ship going through reaches (`MouthBits`): who stands further off is seen. And a
   station's shield draws the scene over again, the hidden ship with it, so there what hides the ship counts a hundredfold.

9. **The view.** A mouse-steered cockpit loses its camera mode while no gyro works, and the game then resets the camera's angle
   and distance; with ours off for a trip that happened twice. The mode is held (`CameraMode`). Round each move the view is also
   locked to the ship (`Rules/ViewLock.cs`): whatever the game does to it in those moments is taken off at once and let in
   slowly, and the log says what it was. The engine itself holds the last picture for 4 frames when a view jumps.
10. **Nothing changes on the frame of a move.** In the lane the trip's two mouths hum from where the tunnel's ends are drawn
   (`RideView.HeardAt`), so the entrance's hum falls away behind and the exit's swells ahead, and neither stops dead or starts
   from nothing as the ship is moved. The streamers stay on the ship past the move out until the light has come. An opening's
   colours, going in while it tears or fails, are gone before the ship is taken into its lane. Coming out, the view stays in the
   tunnel until it is past the real opening. A mouth's own light goes and comes over a quarter of a second as the view passes
   into it and out of it. (Flown frame by frame in `tests/RulesTests/SeamTests.cs`.)

Not in the game: the Cinematic camera, which is the preview's film of it.
