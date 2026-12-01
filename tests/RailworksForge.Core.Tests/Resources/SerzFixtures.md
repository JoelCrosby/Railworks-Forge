# SERZ compatibility fixtures

The `Serz*.bin` files and their matching `.bin.xml` files were generated with
`serz64.exe` from the local RailWorks installation on 2026-09-25. The XML files
are the executable's output after decoding the binaries, rather than the XML
originally used to create them.

- `SerzTypes`: signed and unsigned integer widths, floats, and booleans.
- `SerzNodes`: Unicode, escaped text, blobs, and a nil node followed by a sibling.
- `SerzCache`: 300 distinct value names followed in reverse order, exercising
  reuse and rollover of the 255-entry chunk cache.
- `SerzFeatures`: empty parents, signed IDs/references, nested names, vectors,
  and blob grouping across lines.
- `SerzFloats`: scientific notation, negative zero, infinity, and NaN.
- `SerzNaN`: positive and negative, quiet and signalling NaN payloads as 32 and
  64-bit values and in an array. `serz64.exe` writes every negative NaN as
  `-nan(ind)` and every positive one as `nan`. Generated on 2026-11-26.
- `SerzArrays`: arrays of every numeric type and `bool` at their limits,
  infinities and negative zero in float arrays, and negative infinity as single
  values. Generated on 2026-11-26. `serz64.exe` crashes on empty arrays and
  writes string array elements as empty strings, so those cases are tested
  without golden XML.
- `SerzControlChars`: strings containing NUL and other characters XML forbids,
  mixed with markup and line breaks. `serz64.exe` writes these as raw bytes, so
  its output is not well-formed XML and is compared using AngleSharp instead.

Other tests compare parsed XML, allowing serialization whitespace and empty-element
syntax to differ while requiring element names, attributes, and values to match.
They require neither a game installation nor Wine.

`SerzDuplicateClose.bin` is a synthetic malformed blueprint with two consecutive
closing records for `AutomaticJunctionEntity`. It reproduces the structural
error in A_PK10/Pack_Commun's `Levier2_Levier3 D.bin` without including game data.
The native converter emits invalid XML for that structure, so there is no golden
XML fixture. Tests require a diagnostic containing the filename and element names
and verify that rolling-stock discovery skips the unrelated track-rules blueprint.

`RouteTracks.bin` is a small route's `Networks/Tracks.bin`, `TrackSection.bin` is
Kuju/RailSimulator's `bath_temp_track01.bin` and `SceneryInTrackFolder.bin` is its
`gen_track_gravel_mask.bin`, a scenery blueprint kept beside the track sections.
Their `.bin.xml` files were converted with the internal converter on 2026-12-01.
Track tests read the binaries directly and compare against the XML.
