# Mouth shapes (visemes)

With `--visemes`, `verbalize` writes one `.visemes.json` file for each line. It says which mouth shape comes when:

```json
{
  "lineId": "harbour-mara-02",
  "provider": "azure",
  "visemeSet": "azure",
  "durationMs": 1662,
  "visemes": [
    { "offsetMs": 50, "visemeId": 0 },
    { "offsetMs": 100, "visemeId": 20 }
  ]
}
```

Each shape lasts until the next one starts. `visemeSet` says which column of this table the numbers belong to:

| Number | `azure` (Azure's voices) | `sapi5` (Windows' own voices) | Mouth shape in the Unity sample |
|---|---|---|---|
| 0 | silence | silence | Rest |
| 1 | æ, ə, ʌ | ae, ax, ah | Open |
| 2 | ɑ | aa | Open |
| 3 | ɔ | ao | Round |
| 4 | ɛ, ʊ | ey, eh, uh | Middle |
| 5 | ɝ | er | Middle |
| 6 | j, i, ɪ | y, iy, ih, ix | Wide |
| 7 | w, u | w, uw | Pucker |
| 8 | o | ow | Round |
| 9 | aʊ | aw | Open |
| 10 | ɔɪ | oy | Round |
| 11 | aɪ | ay | Open |
| 12 | h | h | Middle |
| 13 | ɹ | r | Pucker |
| 14 | l | l | Tongue |
| 15 | s, z | s, z | Wide |
| 16 | ʃ, tʃ, dʒ, ʒ | sh, ch, jh, zh | Pucker |
| 17 | ð | th, dh | Tongue |
| 18 | f, v | f, v | LipTeeth |
| 19 | d, t, n, θ | d, t, n | Tongue |
| 20 | k, g, ŋ | k, g, ng | Middle |
| 21 | p, b, m | p, b, m | LipsClosed |

The two sets differ in one place: the "th" of "think" is 19 in Azure's and 17 in Windows'. Both use the same mouth shape in the sample.

The sounds come from Microsoft's pages for [Azure](https://learn.microsoft.com/azure/ai-services/speech-service/how-to-speech-synthesis-viseme) and for [SAPI 5](https://learn.microsoft.com/previous-versions/windows/desktop/ms720881(v=vs.85)). The last column is this project's own choice, and it is a starting point to change.

## Moving a face in Unity

[`VerbalizeVisemePlayer.cs`](../samples/Unity/VerbalizeVisemePlayer.cs) needs no other package.

1. Copy the script and the generated files into your project.
2. Add the script to your character. Fill in **Face** for a 3D mesh with blend shapes, or **Mouth** for a 2D sprite.
3. In **Shapes**, put the names of your own blend shapes, or your mouth sprites, next to each mouth shape.
4. Call `Play(clip, visemes)` with the line's sound and its `.visemes.json` file.
