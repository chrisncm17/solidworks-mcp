# Tools

129 tools. Generated from `server/tools.mjs` by `npm run tools` - do not edit by hand.

## Session and documents

### `sw_checkpoint`

Save current managed document as a NEW native backup with matching extension, without changing active filename. Includes edits; does not overwrite. Assembly/drawing referenced files are not duplicated (not Pack and Go). Resume with sw_resume_document.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `name` | string | yes |  |

### `sw_close_document`

Close a document opened in this MCP session. Refuses unsaved changes unless discard_changes=true (changes are lost; never saved).

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `discard_changes` | boolean |  |  |

### `sw_configuration`

List the configurations of a managed part/assembly (action list) or activate one (action activate, name) and rebuild; e.g. an assembly configuration "Free" or "Low". Activation is unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `action` | `list` \\| `activate` | yes |  |
| `name` | string |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_copy_renamed`

Copy a SAVED assembly, drawing or part plus every file it references into generated\copies\<folder_name>, adding prefix (default copia_) to every file name, and re-link the copies to each other on disk without opening anything. Use it to test on a copy while the user keeps the originals open (SolidWorks cannot open two files with the same name). Verifies every reference resolves inside the new folder; refuses existing folders, missing references and duplicate file names. Open the result with sw_open_project; component names carry the prefix.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `path` | string | yes |  |
| `folder_name` | string | yes |  |
| `prefix` | string |  |  |

### `sw_create_assembly`

Create a native assembly from saved managed parts. Each component is placed with translation in mm and optional rotation around global Z in degrees, then FIXED. This is a static assembly, not an assembly with mechanical mates. References the managed part files; keep them with the assembly.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `name` | string | yes |  |
| `template` | string | yes |  |
| `components` | array of object | yes |  |

### `sw_create_part`

Create and save an empty native SLDPRT using an existing absolute PRTDOT template. Returns document_id. Does not overwrite files. v3.22 a name without extension gets .SLDPRT.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `name` | string | yes |  |
| `template` | string | yes |  |

### `sw_document_units`

Units saved IN the part/assembly for Calcular > Propiedades fisicas with "Utilizar configuraciones de documento": action get, or set mass_length (default in), mass (default lb), volume (default mm3), decimals (default 4). Switches the unit system to Custom but keeps the linear units and decimals of dimensions unchanged. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `action` | `get` \\| `set` | yes |  |
| `mass_length` | `mm` \\| `cm` \\| `m` \\| `in` \\| `ft` |  |  |
| `mass` | `mg` \\| `g` \\| `kg` \\| `lb` |  |  |
| `volume` | `mm3` \\| `cm3` \\| `m3` \\| `in3` \\| `ft3` |  |  |
| `decimals` | integer (>= 0, <= 8) |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_environment` (read-only)

Discover installed part templates, material databases, thread profile types and exact sizes, and managed filenames. Does not open or modify documents.

### `sw_exam_ready`

Exam day check in one call, before anything else: MCP version and tool count (if this tool is missing from the chat, the app has an old MCP loaded: restart Claude Desktop), free RAM (under 3 GB SolidWorks crawls), the MCP own SolidWorks (sw_instance) and the generated folder. start:true also starts the MCP own SolidWorks minimized when it is not running (about a minute); without start nothing is opened. last_steps: the last builds, drawings and answer sheets recorded in generated/exam_state.json (to resume after a crash or a restart). prebuild ["M8x30","M6x20"]: builds those ISO bolts with their washer and nut WITHOUT material (about 35 s per size), so in the exam a plan with make or a tornilleria kit only copies them and sets the material.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `start` | boolean |  |  |
| `wait` | boolean |  | With start: false returns at once and SolidWorks starts in the background (read the drawing meanwhile; the first SolidWorks call waits for it). background_jobs shows it and background drawings. |
| `prebuild` | array of string |  |  |

### `sw_import_model`

v3.9 Import a STEP, IGES, Parasolid (x_t/x_b) or ACIS (sat) file as a NEW managed part (name .SLDPRT) or assembly (name .SLDASM, its parts are saved next to it). The source is COPIED to generated/imports and only the copy is read: the original is never opened or changed. Reports solid and surface bodies (surfaces only = no valid mass). Imported geometry has no feature history; assign the material before reading mass. Returns document_id.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `source` | string | yes |  |
| `name` | string | yes |  |

### `sw_instance`

One SolidWorks for the user, one for the MCP. status: which SolidWorks processes exist and which one the MCP uses. start: opens a SECOND SolidWorks only for the MCP, minimized (takes about a minute), so the user keeps working in theirs and files with the same name can be open in both; every chat then uses it. show / minimize: let the user watch it. use_shared: back to working in the user SolidWorks. stop: closes the MCP SolidWorks only if nothing is unsaved. cleanup_orphans: closes SolidWorks processes the MCP started earlier that are still alive after a crash (never the user one, never one with documents outside generated); include_unrecorded also takes ones started before this record existed. start does the recorded cleanup by itself. Nothing starts on its own.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `action` | `status` \\| `start` \\| `show` \\| `minimize` \\| `use_shared` \\| `stop` \\| `cleanup_orphans` |  |  |
| `include_unrecorded` | boolean |  |  |

### `sw_open_copy`

Copy a saved SLDPRT into the managed folder and open the copy for editing. Never overwrites an existing file. Rejects unsaved source documents. Returns document_id.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `source` | string | yes |  |
| `name` | string | yes |  |

### `sw_open_project`

Open a USER part, assembly or drawing in place (outside generated) after an AUTOMATIC BACKUP of the file and every referenced file into generated/backups/<timestamp>_<name> with a manifest. Refuses documents already open with unsaved changes. The returned document_id works with all tools; sw_save writes to the user files. Also refuses when any referenced document is open with unsaved changes, and when references are missing unless allow_missing_references=true. Backups record SHA-256 per file. Restore with sw_restore_backup. adopt_open=true takes back a document already open in place here (the id of an earlier session is gone), keeping its unsaved changes.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `path` | string | yes |  |
| `allow_missing_references` | boolean |  |  |
| `adopt_open` | boolean |  |  |

### `sw_restore_backup`

List backups made by sw_open_project (action=list) or restore one (action=restore, backup_name): copies every backed-up file back to its original path. Refuses while any of those documents is open; snapshots the current files first so a restore can itself be undone.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `action` | `list` \\| `restore` | yes |  |
| `backup_name` | string |  |  |

### `sw_resume_copy`

Reopen a named SLDPRT from the managed generated folder of this server. Does not adopt arbitrary user files. Returns a new session document_id.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `name` | string | yes |  |

### `sw_resume_document`

Resume an existing managed native part, assembly or drawing by filename, also a copy of sw_copy_renamed. If it is already open it takes it as it is, with its unsaved changes (this is how to reach a document whose id was lost; then sw_close_document). Returns a new session document_id. Part editing tools cannot edit assemblies/drawings.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `name` | string | yes |  |

### `sw_save`

allow_errors: save anyway, reporting the problems; default refuses to save a model with rebuild errors, invalid sketches, broken mates, missing components or a part without bodies. Rebuild and save only the managed document associated with document_id. Refuses detected feature/sketch errors including absorbed sketches. Returns saved path and inspection. Saves only managed documents or user files authorized by sw_open_project (which backed them up first); blocked after an interference check that altered the document. Assemblies and drawings: include_references=true also saves referenced parts/subassemblies marked modified (a drawing: e.g. the flat-pattern configuration a flat view adds to its part) (typically converted from an older SolidWorks version), backing up first any that live outside the managed folder; needed before sw_pack_and_go. v3.32 clean_view=true leaves the part ready to hand in: hides every sketch, 3D sketch, plane, axis, point and coordinate system (nothing deleted or renamed), turns on Hide All Types (origins) and saves it in isometric view.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `include_references` | boolean |  |  |
| `allow_errors` | boolean |  |  |
| `clean_view` | boolean |  |  |

### `sw_save_body`

v3.9 Save ONE solid body of a multibody managed part as a NEW managed part (Guardar cuerpo): pick it with point_mm (a point ON a face of that body, part coordinates) or body_index. The source part is not changed; the new part is opened (document_id) and its volume returned.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `name` | string | yes |  |
| `point_mm` | array of number (>= -100000, <= 100000) (3) |  |  |
| `body_index` | integer (>= 0, <= 10000) |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_session_health`

Why SolidWorks feels slow: RAM used by SolidWorks and free system RAM, open documents (visible, hidden, unsaved, owned by this MCP session, in use) and hints. action cleanup closes ONLY hidden, saved documents that no visible document uses (leftovers of MCP sessions that died); it never closes a visible or unsaved document. discard_orphans (only in the own SolidWorks of the MCP) also discards unsaved documents of the managed folder that no live chat registered (leftovers of a worker that died); v3.35 also visible ones in a subfolder of generated (except copies and packs), which no tool can reach.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `action` | `report` \\| `cleanup` |  |  |
| `discard_orphans` | boolean |  |  |

### `sw_status` (read-only)

Check connection to an already-open SolidWorks in this Windows user session. Does not open or modify CAD documents.

## Part modeling

### `sw_chamfer`

Keeps the SolidWorks default tree name (features are never renamed); the response returns it. Create an angle-distance chamfer (distance_mm + angle_deg, default 45) or a distance-distance one (distance_mm + distance2_mm) on edges given by edge_points_mm (a point on each edge, fastest) or by inspected edge_references. Distance in mm and angle in degrees, strictly between 0 and 90. SolidWorks lays distance_mm on one face or the other depending on the edge orientation: flip swaps it; distance_face_point_mm (a point on the face where distance_mm goes) makes the tool measure the legs of each straight edge between two planes, rebuild with the flip toggled or split the edges in two chamfers when some came out reversed, refuse a result it cannot match, and check the removed volume (chamfer_check in the answer; without it the legs are only reported). Tangent propagation defaults false.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `edge_references` | array of string |  |  |
| `edge_points_mm` | array of array of number (3) |  | v3.8 faster: one point ON each edge, world mm (no sw_topology needed); nearest edge within 0.5 mm, a tie is refused |
| `distance_mm` | number (> 0, <= 1000) | yes |  |
| `angle_deg` | number (> 0, < 90) |  |  |
| `distance2_mm` | number (> 0, <= 1000) |  |  |
| `flip` | boolean |  |  |
| `distance_face_point_mm` | array of number (>= -100000, <= 100000) (3) |  |  |
| `tangent_propagation` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_circular_pattern`

Keeps the SolidWorks default tree name (features are never renamed); the response returns it. Circular pattern of named features: count instances equally spaced over angle_deg (default 360) around axis X, Y or Z (reference axis created from the default planes) or around axis_edge_reference (circular or linear edge from sw_topology). v3.31 body_points_mm instead of features patterns bodies (Sólidos y superficies): one point on a face of each body, e.g. one propeller blade knit to a solid, x4; the answer gives volume before/after and the solid body count. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `features` | array of string |  |  |
| `body_points_mm` | array of array of number (3) |  |  |
| `count` | integer (>= 2, <= 360) | yes |  |
| `angle_deg` | number (> 0, <= 360) |  |  |
| `axis` | `X` \\| `Y` \\| `Z` |  |  |
| `axis_edge_reference` | string |  |  |
| `reverse` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_create_cylinder`

Create and save a new native parametric cylinder. Dimensions are millimeters; template is an absolute existing .PRTDOT path. Use explicit user dimensions or clearly labeled demonstration values.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `name` | string | yes |  |
| `template` | string | yes |  |
| `radius_mm` | number (> 0, <= 1000) | yes |  |
| `depth_mm` | number (> 0, <= 10000) | yes |  |

### `sw_create_sketch`

Keeps the SolidWorks default tree name (features are never renamed); the response returns it. Create a 2D sketch from lines, arcs, circles, slots (start/end centers + width) and v3.21 ellipses (center, radius_x_mm along local X, radius_y_mm along local Y, angle_deg turns both) and v3.25 splines (points_mm it passes through; closed returns to the first point and makes a loft profile) on a reference plane (zero-based tree order: 0 Front, 1 Top, 2 Right, then planes made with sw_ref_plane) OR planar face reference. Coordinates are mm in local sketch XY, not world XY. Default fix_geometry=false leaves ordinary editable geometry; true adds fixed constraints, not driving dimensions. dimension=true instead FULLY DEFINES the sketch with relations and driving dimensions to the origin (SolidWorks Fully Define Sketch) without moving anything, and v3.20 puts them in order (horizontal ones in rows under the sketch, vertical ones in columns to its left, the shortest nearest, none on top of another; radii and diameters just outside their arc; dimension_order says how many moved), so drawings get complete dimensions via sw_drawing_annotate and sw_set_dimension can change sizes later; if dimensioning fails (sketch moved or not fully defined) the new sketch is deleted and the error says so. Put the part origin at a corner or center of the profile for clean drawing dimensions (they are measured from the origin). dimension and fix_geometry are exclusive. fillets rounds corners and chamfers bevels them (distance, distance+distance2 or distance+angle_deg) at the point where two segments meet (local mm). Returns sketch_normal (world).

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `plane_index` | integer (>= 0, <= 50) |  |  |
| `face_reference` | string |  |  |
| `face_point_mm` | array of number (3) |  | v3.8 faster: a point on the planar face (world mm), no sw_topology needed |
| `entities` | array of object or object or object or object or object or object or object | yes |  |
| `fix_geometry` | boolean |  |  |
| `dimension` | boolean |  |  |
| `dimension_style` | `baseline` \\| `drawing` |  | v3.22 with dimension=true. drawing: each inclined line gets its length (aligned) and its angle to a line that meets it, horizontal or vertical first, as school drawings show them; Fully Define adds the rest. baseline (default): only horizontal and vertical offsets from the origin. |
| `fillets` | array of object |  |  |
| `chamfers` | array of object |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_cut`

Keeps the SolidWorks default tree name (features are never renamed); the response returns it. Cut a solid using a closed sketch. mm units; blind requires depth_mm; through_all ignores depth. Prefer direction (+X..-Z) over reverse; start_offset_mm starts away from the sketch plane. Check intersection and expected volume; not saved automatically.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `sketch` | string | yes |  |
| `depth_mm` | number (> 0, <= 10000) |  |  |
| `end_condition` | `blind` \\| `through_all` \\| `through_all_both` \\| `up_to_next` \\| `up_to_surface` \\| `offset_from_surface` | yes |  |
| `reverse` | boolean |  |  |
| `direction` | `+X` \\| `-X` \\| `+Y` \\| `-Y` \\| `+Z` \\| `-Z` |  | World axis the material goes toward (replaces reverse; must be perpendicular to the sketch). |
| `start_offset_mm` | number (>= -10000, <= 10000) |  | Start this many mm from the sketch plane, along the extrusion direction. |
| `depth2_mm` | number (> 0, <= 10000) |  |  |
| `draft_deg` | number (> 0, < 89) |  |  |
| `draft_outward` | boolean |  |  |
| `face_reference` | string |  |  |
| `offset_mm` | number (> 0, <= 10000) |  |  |
| `offset_reverse` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_delete_feature`

Delete a named feature and its absorbed sketch from a managed part (for example a failed attempt), so the FeatureManager tree stays clean. Refused BEFORE deleting when other features depend on it (delete those first). v3.21 the response lists deleted_sketches (a loft takes all its profiles with it); keep_sketches=true deletes only the feature and keeps its sketches to reuse them (kept_sketches). Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `name` | string | yes |  |
| `keep_sketches` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_delete_relation`

Delete one inspected sketch relation on a managed copy. Require its current index and type from sw_relations. Rebuild and inspect afterwards; not automatically saved.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `sketch` | string | yes |  |
| `index` | integer (>= 0, <= 10000) | yes |  |
| `expected_type` | integer (>= 1, <= 100) | yes |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_dome`

v3.16 Dome (Cupula) on a planar face: face_point_mm a point ON the face, height_mm, reverse=true makes it concave, elliptical=true on a circular or elliptical face. Returns volume before/after. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `face_point_mm` | array of number (>= -100000, <= 100000) (3) | yes |  |
| `height_mm` | number (> 0, <= 10000) | yes |  |
| `reverse` | boolean |  |  |
| `elliptical` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_draft`

Keeps the SolidWorks default tree name (features are never renamed); the response returns it. Draft (ángulo de salida, neutral plane): faces in face_references are tilted angle_deg about their edge on the neutral face. Default tilts the faces OUTWARD from the neutral face (part grows away from it); flip=true tilts them inward (measured in batchA-test). Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `neutral_face_reference` | string | yes |  |
| `face_references` | array of string | yes |  |
| `angle_deg` | number (> 0, < 90) | yes |  |
| `flip` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_draft_analysis` (read-only)

v3.16 Draft analysis (Analisis de angulo de salida), read only: every face of the part against the pull direction [x,y,z]: positive (comes out with one half), negative (with the other), requires_draft (below min_draft_deg, default 1) or straddle (crosses from one to the other: needs a split line). Returns counts, areas, whether it can be molded without changes and the faces, the problem ones first (max_faces, default 100).

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `direction` | array of number (>= -100000, <= 100000) (3) | yes |  |
| `min_draft_deg` | number (>= 0, <= 45) |  |  |
| `max_faces` | integer (>= 1, <= 2000) |  |  |

### `sw_equations` (read-only)

Read equations and global variables from the ACTIVE document, including unsaved parts and active sketches. Requires exact expected_title from the user/current UI. Does not activate, rebuild, evaluate, edit or save. Uncommitted dialog text may be absent. API read status is not a full syntax diagnosis.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `expected_title` | string | yes |  |

### `sw_extrude`

Keeps the SolidWorks default tree name (features are never renamed); the response returns it. Extrude a closed planar sketch as a solid boss. Length is mm. Default blind, merge=true. Prefer direction (+X..-Z) over reverse. start_offset_mm starts away from the sketch plane. Requires depth_mm. Changes remain unsaved; inspect and save afterwards.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `sketch` | string | yes |  |
| `depth_mm` | number (> 0, <= 10000) |  |  |
| `end_condition` | `blind` \\| `mid_plane` \\| `through_all` \\| `through_all_both` \\| `up_to_next` \\| `up_to_surface` \\| `offset_from_surface` |  |  |
| `reverse` | boolean |  |  |
| `direction` | `+X` \\| `-X` \\| `+Y` \\| `-Y` \\| `+Z` \\| `-Z` |  | World axis the material goes toward (replaces reverse; must be perpendicular to the sketch). |
| `start_offset_mm` | number (>= -10000, <= 10000) |  | Start this many mm from the sketch plane, along the extrusion direction. |
| `depth2_mm` | number (> 0, <= 10000) |  |  |
| `draft_deg` | number (> 0, < 89) |  |  |
| `draft_outward` | boolean |  |  |
| `face_reference` | string |  |  |
| `offset_mm` | number (> 0, <= 10000) |  |  |
| `offset_reverse` | boolean |  |  |
| `merge` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_extrude_edit`

Change an EXISTING extrusion (boss or cut) without redrawing it: end_condition of direction 1 (blind, mid_plane, through_all), depth_mm and/or reverse. Example: a plate extruded mid-plane whose Alzado must be a face so a plane-based mate rests it on another part. v3.34 all_bodies=true: feature scope = all bodies (a cut whose scope kept a fixed body fails when an unrelated earlier sketch is deleted). Returns the definition before/after and the planar faces it now makes (check which side the material went). Guarded; compare volume before sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `name` | string | yes |  |
| `end_condition` | `blind` \\| `mid_plane` \\| `through_all` |  |  |
| `depth_mm` | number (> 0, <= 10000) |  |  |
| `reverse` | boolean |  |  |
| `all_bodies` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_fillet`

Keeps the SolidWorks default tree name (features are never renamed); the response returns it. Create a constant-radius fillet on edges given by edge_points_mm (a point on each edge, fastest) or by inspected edge_references. radius_mm is mm. v3.16 end_radii_mm [a, b] instead makes a variable-radius fillet on ONE edge, a at the start of the edge and b at its end (SolidWorks decides which end is the start: read the result and swap them if needed); v3.32 with mid_radius_mm the middle of that edge gets its own radius, e.g. 7 - 15 - 7. A part with only surface bodies works too (edge_points_mm). Tangent propagation defaults false. Refresh topology after edits.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `mid_radius_mm` | number (> 0, <= 1000) |  |  |
| `end_radii_mm` | array of number (> 0, <= 1000) (2) |  |  |
| `edge_references` | array of string |  |  |
| `edge_points_mm` | array of array of number (3) |  | v3.8 faster: one point ON each edge, world mm (no sw_topology needed); nearest edge within 0.5 mm, a tie is refused |
| `radius_mm` | number (> 0, <= 1000) |  |  |
| `tangent_propagation` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_helix`

Keeps the SolidWorks default tree name (features are never renamed); the response returns it. Helix (hélice) from a sketch with ONE circle (diameter and centre): pitch_mm and revolutions (height = pitch x revolutions). Use it as the path of sw_sweep (springs, threads). Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `sketch` | string | yes | Optional for new features: omit it to keep the SolidWorks default tree name (features are never renamed). Required when referring to an existing feature or sketch. |
| `pitch_mm` | number (> 0, <= 1000) | yes |  |
| `revolutions` | number (> 0, <= 1000) | yes |  |
| `clockwise` | boolean |  |  |
| `reverse` | boolean |  |  |
| `start_angle_deg` | number (>= 0, <= 360) |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_hole_wizard`

Keeps the SolidWorks default tree name (features are never renamed); the response returns it. Hole wizard (asistente para taladro), ISO: type hole (size like Ø6.0), counterbore/countersink/tap (size like M6). point_mm (world mm) must lie on the planar face where the hole starts; depth_mm for blind, omit for through all (tap: blind only). Taps are cut at the MAJOR diameter (M6 -> Ø6) down to the thread depth; SolidWorks picks it (2xD, deeper than a short drill: it can go through the part, a warning says so) unless thread_depth_mm is given (tap; verified, refused if not applied); the answer reports the real definition (drill and thread diameter/depth) and the removed volume; some tap depths (e.g. M6 x 12) give an invalid feature, which the MCP removes and reports. Unknown sizes are refused (in a blind hole SolidWorks would silently use Ø0.16; a through drill hole uses the nominal diameter). Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `type` | `hole` \\| `counterbore` \\| `countersink` \\| `tap` | yes |  |
| `standard` | `iso` \\| `ansi_metric` |  | Hole standard (default iso). ansi_metric when the drawing says Ansi Metric (countersink = flat head 82 deg). |
| `size` | string | yes |  |
| `point_mm` | array of number (>= -10000, <= 10000) (3) | yes |  |
| `depth_mm` | number (> 0, <= 10000) |  |  |
| `thread_depth_mm` | number (> 0, <= 10000) |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_linear_pattern`

Keeps the SolidWorks default tree name (features are never renamed); the response returns it. Linear pattern of named features: count instances (including the seed) spaced spacing_mm along axis X, Y or Z or along a linear edge (axis_edge_reference). reverse flips the direction. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `features` | array of string | yes |  |
| `count` | integer (>= 2, <= 1000) | yes |  |
| `spacing_mm` | number (> 0, <= 10000) | yes |  |
| `axis` | `X` \\| `Y` \\| `Z` |  |  |
| `axis_edge_reference` | string |  |  |
| `reverse` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_loft`

Keeps the SolidWorks default tree name (features are never renamed); the response returns it. Loft (recubrir) through 2-10 closed profile sketches, in order (each on a different plane, e.g. sketches on sw_ref_plane planes). cut=true removes material (loft cut). merge defaults true. v3.16 guides = open sketches or curves that touch every profile; start_constraint / end_constraint normal leaves or reaches the end profile perpendicular to it (none by default); v3.33 start_length / end_length 0.1 to 10 (default 1) how far that direction is kept (smaller = flatter), and an end profile can be a sketch with one point (a dome); closed=true joins the last profile to the first (3 or more). Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `profiles` | array of string | yes |  |
| `guides` | array of string |  |  |
| `start_constraint` | `none` \\| `normal` |  |  |
| `end_constraint` | `none` \\| `normal` |  |  |
| `start_length` | number (> 0, <= 10) |  |  |
| `end_length` | number (> 0, <= 10) |  |  |
| `closed` | boolean |  |  |
| `cut` | boolean |  |  |
| `merge` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_mirror`

Keeps the SolidWorks default tree name (features are never renamed); the response returns it. Mirror named features of a managed part about a reference plane (plane_index: 0 Front, 1 Top, 2 Right, then created planes), or v3.20 whole bodies, solid or surface (body_points_mm: a point on a face of each; merge joins solids that touch the plane, knit joins surfaces). Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `features` | array of string |  |  |
| `body_points_mm` | array of array of number (>= -100000, <= 100000) (3) |  |  |
| `merge` | boolean |  |  |
| `knit` | boolean |  |  |
| `plane_index` | integer (>= 0, <= 50) | yes |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_move_body`

Mover/Copiar solido: fixes a part modeled on the wrong plane (origin or axes not as in the drawing) WITHOUT redrawing it. rotate_deg [x,y,z] turns the solid bodies about the part X, then Y, then Z axis (one Mover/Copiar each, right-hand rule) through rotate_about_mm (default the origin); translate_mm [dx,dy,dz] moves them after the rotation. Mass and volume do not change (checked); the result gives the center of mass before and after so it can be compared with the drawing (use sw_find_origin first to learn which rotation is needed). Adds Mover/Copiar features at the end of the tree; unsaved until sw_save. Parts only.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `rotate_deg` | array of number (>= -360, <= 360) (3) |  |  |
| `rotate_about_mm` | array of number (3) |  |  |
| `translate_mm` | array of number (>= -100000, <= 100000) (3) |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_parameters`

Managed parts only. list is read-only; set_global creates/updates a unitless numeric global variable; link assigns a SolidWorks expression to a full dimension name; unlink preserves its current value; delete_global refuses referenced variables. Linear equations use document units (GetUnits returned), not SI. Changes evaluate, rebuild and verify through Guard.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `action` | `list` \\| `set_global` \\| `link` \\| `unlink` \\| `delete_global` | yes |  |
| `name` | string |  |  |
| `value` | number |  |  |
| `dimension` | string |  |  |
| `expression` | string |  |  |

### `sw_part_build`

Build an EDITABLE part from a part IR (part-ir/1): named params (numbers) and expressions (+ - * / ^ ( ) pi sqrt sin cos tan) in features extrude\|cut\|revolve (sketch on front\|top\|right, a previous plane id, or on_face_near [x,y,z]; entities line\|rect\|poly\|circle(d or r)\|arc\|slot\|spline (points [[x,y],...] it passes through, closed; v3.27), all in sketch mm), fillet\|chamfer (edges [{near:[x,y,z]}] world mm; chamfer distance + angle (default 45) or distance2, flip, distance_face_near [x,y,z] = a point on the face the distance is measured on: then it checks both legs and the removed volume), hole (Hole Wizard: type, size, at, depth), linear_pattern\|circular_pattern\|mirror (of: previous ids), plane (from, offset), shell; material {name}; expect {bodies, volume_mm3, box_mm, tolerance_mm3} as expressions, and v3.22 expect.iso {image_path, region_px} compares the built part with the drawing isometric (sw_iso_check) so a part turned over fails the build check. check: validate and list steps (no SolidWorks). build: every sketch fully dimensioned, each step verified (adds/removes material), optional flex_test (sw_part_flex), then every param becomes a SolidWorks global variable and dimensions that ONE IR expression explains get an equation; returns checks and links (ambiguous ones are listed, not linked). edit (document_id, params): change globals, rebuild, re-check expect recomputed with the new values. Keeps default tree names; unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `reuse` | boolean |  | Build only when no identical IR was already built and saved in generated (then the existing part is returned with reused true). The built part is saved. |
| `action` | `check` \\| `build` \\| `edit` | yes |  |
| `ir` | object |  |  |
| `ir_path` | string |  |  |
| `document_id` | string |  |  |
| `params` | object |  |  |
| `template` | string |  |  |
| `link_parameters` | boolean |  |  |
| `flex_test` | boolean or object |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_part_flex`

Managed parts only. Temporarily perturb driving sketch/feature dimensions by pct (default 0.05, fraction) or absolute delta_mm for lengths; angles use pct on radians. Records rebuild errors, lost sketch definition, bodies and volume. Equation/reference/read-only dimensions are reported without editing. Tests write all configurations, restore their individual original SI values and verify within 1e-12 SI, volume within 1e-6 relative. Geometry is checked in the active configuration. Does not save; Guard restores on failure.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `dimensions` | array of string |  |  |
| `pct` | number (> 0, < 1) |  |  |
| `delta_mm` | number (> 0, <= 100000) |  |  |
| `max_dimensions` | integer (>= 1, <= 500) |  |  |

### `sw_radius_dimension`

Add an explicit driving radius dimension to a current arc segment in a managed sketch. Radius in mm. Rebuild is checked; failed edits may remain unsaved.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `sketch` | string | yes |  |
| `segment` | integer (>= 0, <= 10000) | yes |  |
| `radius_mm` | number (> 0, <= 1000) | yes |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_ref_axis`

Keeps the SolidWorks default tree name (features are never renamed); the response returns it. Reference axis from a cylindrical face, a linear edge, two planes (plane_index/feature_name) or two vertices (points). Use it for patterns or angled planes.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `references` | array of object | yes |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_ref_plane`

Keeps the SolidWorks default tree name (features are never renamed); the response returns it. Create a reference plane offset offset_mm from a plane (plane_index) or a planar face (face_reference); flip puts it on the other side. Returns its plane_index for sw_create_sketch and sw_mirror.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `plane_index` | integer (>= 0, <= 50) |  |  |
| `face_reference` | string |  |  |
| `offset_mm` | number (>= 0, <= 10000) | yes |  |
| `flip` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_ref_plane_advanced`

Keeps the SolidWorks default tree name (features are never renamed); the response returns it. Reference plane from 1-3 references (plane_index, face_reference, edge_reference, point_mm vertex or feature_name of an axis/plane) each with a constraint: distance (value mm), angle (value deg, needs an edge/axis reference too), parallel, perpendicular, coincident, midplane; flip per reference. Returns plane_index.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `references` | array of object | yes |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_relations` (read-only)

Read sketch constraints and status: 2 underdefined, 3 fully defined, 4 overdefined, 5 no solution, 6 invalid. Re-query before deleting a relation.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `sketch` | string | yes |  |

### `sw_revolve`

Keeps the SolidWorks default tree name (features are never renamed); the response returns it. Revolve a closed sketch profile around the ONE construction line (construction=true) in the same sketch. angle_deg defaults 360. cut=true removes material (revolved cut). The profile must stay on one side of the axis. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `sketch` | string | yes |  |
| `angle_deg` | number (> 0, <= 360) |  |  |
| `cut` | boolean |  |  |
| `reverse` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_rib`

Keeps the SolidWorks default tree name (features are never renamed); the response returns it. Rib (nervio) from an OPEN sketch: thickness_mm, two_sided (default true), flip_material if it grows away from the walls, normal_to_sketch to extrude perpendicular to the sketch. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `sketch` | string | yes | Optional for new features: omit it to keep the SolidWorks default tree name (features are never renamed). Required when referring to an existing feature or sketch. |
| `thickness_mm` | number (> 0, <= 1000) | yes |  |
| `two_sided` | boolean |  |  |
| `flip_thickness` | boolean |  |  |
| `flip_material` | boolean |  |  |
| `normal_to_sketch` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_scale_uniform`

Uniformly scale a managed copy. This changes EVERY length including holes and thickness; use only when the user authorizes scaling rather than correction to fixed drawing dimensions.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `factor` | number (>= 0.01, <= 100) | yes |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_set_dimension`

Set a named dimension on a managed copy and rebuild. value_si is meters for lengths and radians for angles (0 allowed, e.g. a mate distance). Also works on assembly mate dimensions such as D1@Distancia1. Changes are unsaved until sw_save. Invalid rebuilds are tool errors and may leave the copy modified.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `name` | string | yes |  |
| `value_si` | number (>= 0, <= 1000) | yes |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_set_material`

Assign a SolidWorks library material, written as in the drawing in Spanish or English (Hierro dúctil / Ductile Iron, Caucho / Rubber, AISI 304, Oro puro / Pure Gold, AISI 1020…), verified by library id. Part: active configuration. Assembly: component (its part file and referenced configuration change for every instance; save with include_references). database defaults to SOLIDWORKS Materials; a custom database is given by the NAME of its .sldmat (e.g. Cohete C1 (OpenRocket)) or by its full path when the file is in a folder registered in Options > File Locations > Material Databases (SolidWorks reads no other place); otherwise the error lists those folders and their databases. A failed assignment keeps the previous material and, when nothing changed, does not block editing or saving. Does not invent density or override mass.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `database` | string |  |  |
| `material` | string | yes |  |
| `component` | string |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_sheet_metal`

Chapa metálica on a managed part. action base_flange: closed profile sketch (or open + depth_mm) → base flange with thickness_mm, bend_radius_mm (default = thickness), k_factor (default 0.5), reverse. action edge_flange: straight sheet edge given by edge_point_mm (a point ON the edge in part coordinates, not a corner), length_mm, angle_deg (default 90), position material_inside\|material_outside\|bend_outside, flip; the part must be folded. action flatten: flat true (default) unfolds via the Flat-Pattern feature, false folds back. v3.49 fixed_face_point_mm [x,y,z] (a point on a flat face of the FOLDED part) resets the fixed face of the Flat-Pattern first: one whose fixed face was lost unsuppresses without error but leaves the part folded, and no drawing flat view can be made. action export_flat: SAVED part → new DXF/DWG of the flat pattern (geometry + bend lines) in generated. v3.9 action sketched_bend (Pliegue croquizado): sketch = a sketch with the bend line drawn on a flat face of the FOLDED sheet, fixed_point_mm = a point on the face that stays put, angle_deg (default 90), position material_inside (default) \| material_outside \| bend_outside, bend_radius_mm (default the sheet radius), flip. action hem (Dobladillo): edge_point_mm on a long straight sheet edge, hem_type closed (default) \| open \| teardrop \| rolled, position inside \| outside, length_mm (closed/open), gap_mm (open), angle_deg and bend_radius_mm (teardrop/rolled), flip. Both are removed again if they fail. v3.31 edge_flange edge_points_mm (instead of edge_point_mm): several edges in ONE flange feature, mitred at the corners with gap_mm (Brida de arista con varias aristas). v3.31 sketched_bend position bend_centerline puts the bend centered on the sketched line, as the bend lines of a flat-pattern drawing. v3.31 action unfold (Desplegar): fixed_point_mm = a point on a FLAT face that stays put; every bend (or only the bends named in bends) opens (Unfold feature) so cuts can be sketched on the flat sheet; then action fold (Doblar, same fixed_point_mm on the face that stayed) closes them again (Fold feature), as the class videos do. action flat_size (calculator, changes nothing): unfolds with the Flat-Pattern, measures the flat sheet (length and width along its two largest box directions, area of one side) and folds back, to check a flat length such as 242.25 against the drawing. v3.43 action bend_order {order?: {bend name: n}, reverse?}: the order of the bends (Reorder Bends of the flat pattern), which numbers the tags of the bend table of a drawing; with nothing else it lists each bend (order, parent feature, angle, radius, direction); reverse true turns the whole order around. v3.33 edge_flange width_mm (and offset_mm along the edge): a flange narrower than its edge, as Edit Flange Profile does (ears, tabs), with rectangular relief 0.5. v3.32 action gusset (Cartela de chapa): a rib pressed across a bend: face_points_mm = a point on each of the two flat faces at the bend, indent_depth_mm, width_mm, thickness_mm (default the sheet), gusset_type rounded (default) \| flat, edge_fillet_mm, inner_fillet_mm, outer_fillet_mm, offset_mm along the bend; removed again if it fails. v3.39 action forming_tool (Herramienta de conformar): tool = a .sldftp path or the name of one in design library\forming tools (louver, arc lance, dimple, counter sink emboss...), face_point_mm = a point ON a flat face of the folded sheet where it goes, rotate_deg, flip (other side of the sheet), config; returns placement_points_mm (where SolidWorks put it) and the volume before and after; removed again if it fails. v3.39 action params: change thickness_mm, bend_radius_mm and/or k_factor of an EXISTING sheet metal part (Sheet-Metal feature, and the Base-Flange when it overrides them); lists flanges/sketched bends with their own radius or bend allowance (use_default:true makes them follow the part); reverse_thickness:true moves the sheet to the other side of the base sketch; put back if the part does not rebuild. flat_size also returns bend_lines (u along the longest edge, v across, from the corner of the sheet) to check the distances shown on the flat pattern of a drawing. Keeps default tree names; unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `action` | `base_flange` \\| `edge_flange` \\| `flatten` \\| `export_flat` \\| `sketched_bend` \\| `hem` \\| `unfold` \\| `fold` \\| `flat_size` \\| `gusset` \\| `forming_tool` \\| `params` \\| `bend_order` | yes |  |
| `use_default` | boolean |  |  |
| `order` | object |  |  |
| `reverse_thickness` | boolean |  |  |
| `tool` | string |  |  |
| `face_point_mm` | array of number (>= -10000, <= 10000) (3) |  |  |
| `rotate_deg` | number (>= -360, <= 360) |  |  |
| `config` | string |  |  |
| `face_points_mm` | array of array of number (>= -10000, <= 10000) (3) (2) |  |  |
| `indent_depth_mm` | number (> 0, <= 1000) |  |  |
| `width_mm` | number (> 0, <= 1000) |  |  |
| `edge_fillet_mm` | number (> 0, <= 1000) |  |  |
| `inner_fillet_mm` | number (> 0, <= 1000) |  |  |
| `outer_fillet_mm` | number (> 0, <= 1000) |  |  |
| `gusset_type` | `rounded` \\| `flat` |  |  |
| `offset_mm` | number (>= -10000, <= 10000) |  |  |
| `sketch` | string |  |  |
| `fixed_point_mm` | array of number (>= -10000, <= 10000) (3) |  |  |
| `bends` | array of string |  |  |
| `hem_type` | `closed` \\| `open` \\| `teardrop` \\| `rolled` |  |  |
| `gap_mm` | number (> 0, <= 1000) |  |  |
| `thickness_mm` | number (> 0, <= 100) |  |  |
| `bend_radius_mm` | number (> 0, <= 1000) |  |  |
| `k_factor` | number (> 0, < 1) |  |  |
| `depth_mm` | number (> 0, <= 10000) |  |  |
| `reverse` | boolean |  |  |
| `fixed_face_point_mm` | array of number (>= -10000, <= 10000) (3) |  |  |
| `edge_point_mm` | array of number (>= -10000, <= 10000) (3) |  |  |
| `edge_points_mm` | array of array of number (>= -10000, <= 10000) (3) |  |  |
| `length_mm` | number (> 0, <= 10000) |  |  |
| `angle_deg` | number (> 0, <= 360) |  |  |
| `position` | `material_inside` \\| `material_outside` \\| `bend_outside` \\| `bend_centerline` \\| `inside` \\| `outside` |  |  |
| `flip` | boolean |  |  |
| `flat` | boolean |  |  |
| `name` | string |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_shell`

Keeps the SolidWorks default tree name (features are never renamed); the response returns it. Shell (vaciado): hollow the part to thickness_mm, removing the faces in face_references (from sw_topology; none = closed hollow). outward=true adds the wall outside. v3.16 face_thickness = walls with their own thickness [{face_reference, thickness_mm}]. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `thickness_mm` | number (> 0, <= 1000) | yes |  |
| `face_references` | array of string |  |  |
| `face_thickness` | array of object |  |  |
| `outward` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_sketch` (read-only)

Read sketch segments, their current indexes, coordinates in meters and relation types. Re-query after each edit; indexes are not stable identifiers.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `name` | string | yes |  |

### `sw_sketch_3d`

v3.16 3D sketch (Croquis 3D): a path that is not in one plane, for sw_sweep or as a guide. points_mm in part coordinates; type polyline (straight segments, default) with optional fillet_mm at every corner, or spline through the points. v3.21 closed=true returns to the first point (do not repeat it): a closed spline is a profile for sw_surface loft, a closed polyline a flat loop. Returns the sketch name. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `points_mm` | array of array of number (>= -100000, <= 100000) (3) | yes |  |
| `type` | `polyline` \\| `spline` |  |  |
| `fillet_mm` | number (> 0, <= 10000) |  |  |
| `closed` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_sketch_picture`

v3.24 Put a picture of a drawing (one view of a 3-view, a blueprint) in a NEW sketch at its real scale, to trace splines, profiles and guide curves on it (Sketch Picture). Scale: scale_ref {px_a, px_b, distance_mm} (two pixels of a known length, e.g. the wingspan or the fuselage length) or mm_per_px or width_mm. anchor {px, at_mm} puts that pixel on that sketch point (e.g. the nose or the root leading edge at [0,0]); default the picture center on the origin. crop_px [x0,y0,x1,y1] cuts one view out of a sheet with several (saved as a new png, the original is never changed); flip_x/flip_y mirror and rotate_deg turns it counterclockwise (after the crop). EVERY pixel coordinate is in the ORIGINAL file. px_to_mm returns where given pixels land in the sketch; trace_columns returns the upper and lower outline of the dark drawing per column (sketch mm) to build splines. v3.28: the construction line that Insert Sketch Picture leaves is deleted (construction_lines_removed) and size and position are read back with a fresh handle. For logos in a drawing title block use sw_drawing_sheets action logos. Works in surfaces-only mode (it is a sketch).

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `image_path` | string | yes |  |
| `plane_index` | integer (>= 0, <= 50) |  |  |
| `crop_px` | array of number (>= 0, <= 100000) (4) |  |  |
| `flip_x` | boolean |  |  |
| `flip_y` | boolean |  |  |
| `rotate_deg` | `0` \\| `90` \\| `180` \\| `270` |  |  |
| `scale_ref` | object |  |  |
| `mm_per_px` | number (> 0, <= 1000000) |  |  |
| `width_mm` | number (> 0, <= 1000000) |  |  |
| `anchor` | object |  |  |
| `transparency` | number (>= 0, <= 1) |  |  |
| `px_to_mm` | array of array of number (>= -100000, <= 100000) (2) |  |  |
| `trace_columns` | integer (>= 2, <= 400) |  |  |
| `threshold` | integer (>= 0, <= 255) |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_sketch_plane`

Move an existing sketch onto another planar support (Editar plano de croquis) without redrawing it: face_of_sketch (the face/plane another sketch sits on), plane (reference plane name) or face_reference (sw_topology). Exactly one target. Use it when a sketch shows a ? warning because its support no longer exists (coplanar_from rebuilds that same plane before the sketch and checks the sketch did not move). A datum plane that comes later in the history is reordered before the sketch. Parts only, no 3D sketches. Guarded: compare volume against a rebuild without changes before saving.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `sketch` | string | yes |  |
| `face_of_sketch` | string |  |  |
| `coplanar_from` | string |  | Datum plane parallel to the sketch: a new offset plane through the sketch current plane is inserted before the sketch (lost support) |
| `plane` | string |  |  |
| `face_reference` | string |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_sketch_point`

v3.40 Move one point of a sketch segment of a managed part (point start\|end of a line or arc, center of an arc or circle) to to_mm in SKETCH coordinates (read them with sw_sketch, which gives meters). For free geometry, e.g. a hole whose center has no relation to the tab it sits on; a point held by dimensions or relations stays where they put it, and the answer gives where it really ended up (moved_to_mm). Rebuild is checked; unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `sketch` | string | yes |  |
| `segment` | integer (>= 0, <= 10000) | yes |  |
| `point` | `start` \\| `end` \\| `center` | yes |  |
| `to_mm` | array of number (>= -100000, <= 100000) (2) | yes |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_split_line`

v3.16 Split line (Linea de particion) by projection: the sketch is projected onto the faces given by face_points_mm (a point ON each face), dividing them so part of a face can have its own fillet, draft or appearance (v3.25 faces of surface bodies too, e.g. a camouflage with sw_appearance faces). The body keeps its volume. reverse flips the projection, single_direction projects one way only (a sketch on a plane inside a body then marks only the side it faces). Checks that a face really was divided. v3.26 by intersection instead of a sketch: tool_points_mm (a point on each tool body, e.g. a surface extruded from a sketch line) and/or tool_plane_index divide the faces where they cross them, like a band around a fuselage where a projection is tangent at the top and bottom; hide_tools=true hides the tool bodies afterwards. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `sketch` | string |  | Optional for new features: omit it to keep the SolidWorks default tree name (features are never renamed). Required when referring to an existing feature or sketch. |
| `face_points_mm` | array of array of number (>= -100000, <= 100000) (3) | yes |  |
| `reverse` | boolean |  |  |
| `single_direction` | boolean |  |  |
| `tool_points_mm` | array of array of number (>= -100000, <= 100000) (3) |  |  |
| `tool_plane_index` | integer (>= 0, <= 200) |  |  |
| `hide_tools` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_suppress_feature`

Suppress or unsuppress a named feature in the active configuration of a managed part and rebuild. Dependent features may also change. Create a checkpoint first when recovery is needed.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `name` | string | yes |  |
| `suppressed` | boolean | yes |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_sweep`

Keeps the SolidWorks default tree name (features are never renamed); the response returns it. Sweep (barrido) a closed profile sketch along a path (open sketch or helix feature) that starts on the profile plane. circular_diameter_mm sweeps a round section without a profile sketch (boss only). v3.16 guides = open sketches or curves that touch the profile and shape it along the path (each pierced by a sketch point of the profile); orientation follow_path (default), keep_normal (the section keeps its direction), follow_path_first_guide, follow_first_second_guide, twist_along_path or normal_twist_along_path with twist_deg (turns along the whole path). cut=true removes material. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `profile` | string |  | Optional for new features: omit it to keep the SolidWorks default tree name (features are never renamed). Required when referring to an existing feature or sketch. |
| `path` | string | yes | Optional for new features: omit it to keep the SolidWorks default tree name (features are never renamed). Required when referring to an existing feature or sketch. |
| `guides` | array of string |  |  |
| `orientation` | `follow_path` \\| `keep_normal` \\| `follow_path_first_guide` \\| `follow_first_second_guide` \\| `twist_along_path` \\| `normal_twist_along_path` |  |  |
| `twist_deg` | number (>= -36000, <= 36000) |  |  |
| `circular_diameter_mm` | number (> 0, <= 1000) |  |  |
| `cut` | boolean |  |  |
| `merge` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_tangent`

Add a relation between two current sketch segment indexes; default is tangent. Select the same index twice for a single-entity horizontal or vertical constraint. Re-inspect first; failed constraints may leave unsaved changes. No arbitrary script execution.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `sketch` | string | yes |  |
| `first` | integer (>= 0, <= 10000) | yes |  |
| `second` | integer (>= 0, <= 10000) | yes |  |
| `constraint` | `sgTANGENT` \\| `sgCONCENTRIC` \\| `sgCORADIAL` \\| `sgPARALLEL` \\| `sgPERPENDICULAR` \\| `sgSAMELENGTH` \\| `sgHORIZONTAL` \\| `sgVERTICAL` |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_thread`

Keeps the SolidWorks default tree name (features are never renamed); the response returns it. Create a REAL modeled thread (method cut = removes the profile, default; extrude = adds the profile outward, SolidWorks Extruir rosca) on a circular cylindrical edge using an installed profile and exact size from sw_environment. Native library geometry; do not assume manufacturing suitability. depth_mm in mm, right_handed defaults true, reverse defaults false. Verify direction, feature errors and volume.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `edge_reference` | string | yes |  |
| `profile_type` | string | yes |  |
| `size` | string | yes |  |
| `depth_mm` | number (> 0, <= 1000) | yes |  |
| `right_handed` | boolean |  |  |
| `reverse` | boolean |  |  |
| `method` | `cut` \\| `extrude` |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

## Assemblies

### `sw_add_mate`

Add a mate (relación): coincident, concentric, distance (distance_mm), parallel, perpendicular, angle (angle_deg), symmetric (3 entities: 2 + plane), width (4 entities), screw (pitch_mm), tangent. Entities: {component, plane} (component reference plane such as Alzado/Planta/Vista lateral), {component, local_point_mm, kind face\|edge} = the face/edge of that component through a point in the PART coordinates (robust, preferred), {assembly_plane}, or {point_mm, kind} picked like a click at a world point (view dependent). align closest (default), aligned or anti_aligned; flip. Keeps SolidWorks default mate names. Returns error_code/is_warning of the new mate and moved_components (origin and axes after solving) so you can verify the side it chose; a failed mate is deleted, never left half-made.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `type` | `coincident` \\| `concentric` \\| `distance` \\| `parallel` \\| `perpendicular` \\| `angle` \\| `symmetric` \\| `width` \\| `screw` \\| `tangent` | yes |  |
| `entities` | array of object | yes |  |
| `align` | `closest` \\| `aligned` \\| `anti_aligned` |  |  |
| `flip` | boolean |  |  |
| `distance_mm` | number (>= 0, <= 10000) |  |  |
| `angle_deg` | number (>= 0, <= 360) |  |  |
| `angle_min_deg` | number (>= 0, <= 360) |  | Limit angle mate: with angle_max_deg the part moves only inside [min, max] (e.g. a valve 0 closed to 90 open); angle_deg is the start value |
| `angle_max_deg` | number (>= 0, <= 360) |  |  |
| `distance_min_mm` | number (>= 0, <= 10000) |  | Limit distance mate: with distance_max_mm the part slides only inside [min, max] |
| `distance_max_mm` | number (>= 0, <= 10000) |  |  |
| `pitch_mm` | number (> 0, <= 1000) |  |  |
| `lock_rotation` | boolean |  |  |
| `expect` | object |  | v3.11 where the moved component ORIGIN must end (assembly mm). If the mate lands on the other side it is retried flipped once; if still wrong it is deleted and the call fails with both positions. |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_assembly_batch`

Low-level batch used by sw_assembly_build: insert components [{id,path,fixed,position_mm\|transform,configuration}] and add mates [{name,type,entities (component = plan id),align,flip,distance_mm,angle_deg,...}] in ONE call with one safe-edit check. Prefer sw_assembly_build.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `components` | array of object |  |  |
| `mates` | array of object |  |  |
| `stop_on_error` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_assembly_build`

Batch assembly compiler. check validates without SolidWorks. build uses parts_dir plus plan, never overwrites generated/assemblies/<name>.SLDASM, inserts components and creates mates in order, then coordinate systems and units, saves, verifies mates/assembly_doctor/mass_check, and calls interference LAST (never saves afterwards). On mate failure returns zero-based index, plan name, error and previous moved_components; continue_on_error continues only while the worker outcome is known. Plan: {ir:"assembly-ir/1",name,components:[{id,file,fixed?,position_mm?,transform?,configuration?}],mates:[{name?,type,entities:[{component,plane}\|{assembly_plane}\|{component,local_point_mm,kind:"face"\|"edge"}],align?,flip?,distance_mm?,angle_deg?,pitch_mm?,lock_rotation?,suppressed?}],coordinate_systems?:[{name?,origin_mm,x_axis,y_axis}],units?:{mass_length,mass,volume,decimals},expect?:{mates?,mass?:{value,units:"g"\|"kg"\|"lb"},com?:[{coordinate_system,value:[x,y,z],length_units:"mm"\|"cm"\|"m"\|"in"}],interferences_mm3?:[]}}. Mate types: coincident/concentric/distance/parallel/perpendicular/angle/tangent/screw need 2 entities; symmetric 3, width 4. distance needs distance_mm, angle angle_deg, screw pitch_mm. Prefer align aligned/anti_aligned; closest warns. transform is rigid ArrayData 16 in SI and preserves exported orientation; position_mm must agree if both supplied. Coordinate system names are logical aliases mapped to new default tree names; expect can also use one-based #1, #2. Mass/CM tolerance defaults 0.5 percent (CM also 0.05 mm absolute); interference comparison is an unordered multiset within 1 percent or 0.05 mm3. Verdict pass means all requested numerical/health checks passed, not visual/material certification. No renaming. v3.8 tornilleria: component {id, make:{type:"bolt"\|"washer"\|"nut"\|"countersunk", size:"M3".."M20", length_mm (bolt; overall for countersunk), material}} generates the ISO 4017/7089/4032/10642 part (countersunk head goes flush with head_side) in generated (simplified: no thread) if missing; mate {intent:"fastener", bolt, washer?, nut?, nut_washer?, size?, hole:{component,find}, head_side:{component,find plane}, nut_side, repeat?} expands to seat (coincident anti_aligned) + coaxial (concentric) for each piece, with # and index # per repeat. Kits: plan.kits {name:{components, mates with "@slot"}} and mate {use:name, at:{hole, head_side, nut_side}, repeat, material}; save_kits writes plan.kits to generated/kits/<name>.json to reuse later; built-in kits tornilleria_M8x30 (bolt+washer+nut), tornillo_tuerca_M8x30, tornillo_rondana_M8x30, tornillo_M8x30. v3.8 patterns: plan.patterns [{kind:"circular"\|"linear", seeds:[component ids already mated], count (including the seeds), axis\|direction:{component id, local_point_mm, kind:"face"\|"edge"}, total_angle_deg\|spacing_mm, reverse}] run after the mates with sw_component_pattern: mate only the seeds (24 pegs = 4 seeds and one circular pattern instead of 48 mates; measured 49 s instead of 130 s). Interferences under 0.05 mm3 are round-off and only warn; a pattern instance outside the box of the components that existed before it fails (pattern_outside, try reverse). expect.symmetric ["x","y"] checks CM = 0 on the symmetry axes of a symmetric drawing (needs no reference values). v3.14: worker calls inside a build have no 150 s soft timeout (a 68-mate batch used to leave the assembly open, unsaved and unverified); every component with position_mm or transform is compared with where it ended (verification.posture; a warning, expect.posture true or {tolerance_mm, tolerance_deg} makes it a failure) because a mate on the wrong side gives 0 mate errors; plan.auto_expect true or {tolerance_mm} (default 1) makes every distance/coincident mate check that the component it moves stays at its position_mm and retries it flipped once (use flip:true on a mate to choose the other side yourself); 20 or more components with less than 3 GB of free RAM warns. check returns expanded counts.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `action` | `check` \\| `build` | yes |  |
| `plan` | object | yes |  |
| `parts_dir` | string |  |  |
| `continue_on_error` | boolean |  |  |
| `fix_unsupported` | boolean |  |  |
| `batch` | boolean |  |  |
| `auto_origins` | boolean |  |  |
| `save_kits` | boolean |  |  |
| `defer_rebuild` | boolean |  | One rebuild after the last mate instead of one per mate (every mate is still checked by name). Measured gain is small; default off. |
| `drawing` | object |  | v3.8: large build results come back summarized for the chat (verdict, answers, times, differences, warnings, a summary per verification); the complete result is in details_file. One call: after a passing build also make the assembly drawing (same options as sw_assembly_drawing, name optional). With answers the drawing runs in the background by default (background:false waits): mass and CM come back about 40 s earlier and sw_exam_ready shows the finished drawing. times gives the seconds of every part, the assembly, the answers and the drawing. plan.parts may list part-ir/1 parts to build first (reused when unchanged). |
| `reuse_parts` | boolean |  | plan.parts: reuse a part whose IR is unchanged (0 s). false builds every part again from zero. |
| `answers` | object |  | v3.8 one call: after the build also run sw_answer_sheet with these options (create, mass_units, length_units, decimals). |
| `tolerance_percent` | number (> 0, <= 50) |  |  |
| `keep_open` | boolean |  | v3.11: do not close hidden saved leftovers at the end (default: they are closed to keep SolidWorks fast) |

### `sw_assembly_diff` (read-only)

READ-ONLY: compare two SAVED assemblies (path = yours, reference_path = e.g. the original): components matched by file then nearest position, position (mm) and rotation (deg) differences, configuration and suppression, mate signatures (type + joined files) and values, mass, volume and center of mass, with a verdict. Each assembly is opened read-only and closed in turn, so both may use parts with the same names; refuses if another file with the same name is open (close it first). relative_to_file compares positions in the frame of a component present in both (for assemblies with different origins). configuration / reference_configuration pick configurations.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `path` | string | yes |  |
| `reference_path` | string | yes |  |
| `tolerance_mm` | number (> 0, <= 100) |  |  |
| `tolerance_deg` | number (> 0, <= 90) |  |  |
| `relative_to_file` | string |  |  |
| `configuration` | string |  |  |
| `reference_configuration` | string |  |  |

### `sw_assembly_doctor` (read-only)

Read-only assembly diagnosis: missing references, mate errors, duplicate candidates and remaining component movements. Does not rebuild; a flipped valid mate needs a design reference.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `include_dofs` | boolean |  |  |
| `only_problems` | boolean |  |  |

### `sw_assembly_draft` (read-only)

No SolidWorks: from an assembly drawing (PDF, via analyze) and the folder of parts, a plan skeleton for sw_assembly_build: components with file and count from the parts table (base component fixed), expect with total mass, every center of mass (coordinate system #n and units) and the interference list, expected_materials for sw_mass_check, and a check that the table masses x quantity add up to the total. Mates are left empty to write by intention; v3.8 adds hole_callouts (4x Ø8 on the drawing) and suggested_mates (a fastener intent with repeat when the table has tornillo/rondana/tuerca; faces marked ? are to be filled from the drawing).

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `drawing` | string | yes |  |
| `parts_dir` | string |  |  |
| `name` | string |  |  |

### `sw_assembly_drawing`

Drawing of an assembly or of a PART in ONE call (a part gets no BOM or balloons but its model dimensions, center marks and hole callouts on the three views; dimensions:false skips them; its note defaults to g, mm, 2 decimals): new drawing generated/drawings/<name>.SLDDRW (never overwritten), sheet size (default A3 landscape) and title block from format_path or COPIED read-only from format_from_drawing, properties for the title block, front + top + side views in first angle (default, ISO) or third angle, a shaded isometric (exploded:true uses the assembly exploded view), ONE standard scale that fits (or scale), BOM with MATERIAL and MASA columns, balloons (v3.9: parts hidden in every view get a section view through the front view with their balloons; section:false skips it), a note with the answers (mass and every CM, as sw_answer_sheet with mass_units, length_units, decimals, coordinate_systems), sheet scale 1:1, save and PDF. Give document_id of an open saved assembly or assembly_path. Returns the PDF path, views, scale, BOM rows, answers and warnings; review the PDF for overlaps.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string |  |  |
| `assembly_path` | string |  |  |
| `name` | string | yes |  |
| `size` | `A4` \\| `A3` \\| `A2` \\| `A1` \\| `A0` \\| `letter` \\| `tabloid` |  |  |
| `width_mm` | number (>= 50, <= 5000) |  |  |
| `height_mm` | number (>= 50, <= 5000) |  |  |
| `orientation` | `landscape` \\| `portrait` |  |  |
| `first_angle` | boolean |  |  |
| `format_path` | string |  |  |
| `format_from_drawing` | string |  |  |
| `format_sheet` | string |  |  |
| `properties` | object |  |  |
| `exploded` | boolean |  |  |
| `scale` | number (> 0, <= 100) |  |  |
| `bom` | boolean |  |  |
| `balloons` | boolean |  |  |
| `section` | boolean |  |  |
| `dimensions` | boolean |  |  |
| `answers` | boolean |  |  |
| `mass_units` | `g` \\| `kg` \\| `lb` |  |  |
| `length_units` | `mm` \\| `cm` \\| `m` \\| `in` |  |  |
| `decimals` | integer (>= 0, <= 8) |  |  |
| `coordinate_systems` | array of string |  |  |
| `note_height_mm` | number (>= 1, <= 20) |  |  |
| `pdf` | boolean |  |  |
| `close` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_assembly_export` (read-only)

Read-only export of an open managed assembly as assembly-ir/1, also written to generated/assembly_ir/<name>.json. Components preserve instance ids, paths, configurations, fixed states and rigid Transform2 (ArrayData 16, SI). Mates follow tree order and use explicit alignment/flip plus component planes or unambiguous interior face/edge points in part mm. Unsupported references have kind:unsupported and a reason; warnings must be reviewed before build. Units use the document_units set shape; expect is empty.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |

### `sw_assembly_new`

Create and save a NEW empty assembly at an absolute .SLDASM path (folder must exist; never overwrites). Returns document_id for sw_insert_component / sw_add_mate / sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `path` | string | yes |  |
| `template` | string | yes |  |

### `sw_assembly_repair`

Repair an assembly WITHOUT losing its intended pose. snapshot (name): store every component transform, center of mass, broken mates and constrained status of the good assembly. compare (name): current state vs that snapshot: moved/rotated components, added/missing components, CM shift, newly broken or fixed mates, components whose freedom changed. fix_mates: searches in rounds for mate changes that remove the errors, among broken mates AND mates flagged over-defined (the intruder is often the warned one): keep the mate first (flip dimension side, aligned, anti_aligned, closest), suppress it only with allow_suppress (reported as suppressed_mates). With reference=<snapshot> a solution is accepted only if every error is gone AND the pose matches that snapshot (always pass it when you have a good state); without it, only if nothing outside the changed mates moves. Everything is simulated first; apply=false (default) reports and leaves nothing changed. Then run sw_assembly_doctor to confirm the free movements.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `action` | `snapshot` \\| `compare` \\| `fix_mates` | yes |  |
| `name` | string |  |  |
| `apply` | boolean |  |  |
| `allow_suppress` | boolean |  |  |
| `mates` | array of string |  |  |
| `reference` | string |  |  |
| `tolerance_mm` | number (> 0, <= 10) |  |  |
| `tolerance_deg` | number (> 0, <= 10) |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_collision`

Collision detection (detección de colisiones) on a managed assembly: drive an existing DISTANCE or ANGLE mate (create it first with sw_add_mate on the free degree of freedom) from its current value toward `to` (mm or degrees, ≥ 0) and stop at the FIRST CONTACT: a new interfering component pair (pairs already interfering at the start are ignored; components limits which pairs count) or the mechanical limit where the mates can no longer be solved. Coarse steps (step, default 1/20 of the travel) then bisection to tolerance (default 0.01); a contact thinner than one step can be skipped, so use a step smaller than the thinnest part that could collide. max_evaluations (default 300) caps the work. Returns result collision\|mechanical_limit\|no_contact, contact_value, the colliding pairs and the center of mass at contact; restores the start value unless stay_at_contact. Unsaved.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `mate` | string | yes |  |
| `to` | number (>= 0, <= 100000) | yes |  |
| `step` | number (> 0, <= 100000) |  |  |
| `tolerance` | number (>= 0.0001, <= 100) |  |  |
| `components` | array of string |  |  |
| `stay_at_contact` | boolean |  |  |
| `max_evaluations` | integer (>= 5, <= 5000) |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_component_pattern`

Pattern TOP-LEVEL assembly components (patrón de componentes). kind linear: seeds, count (including the seed), spacing_mm, direction = a straight edge {component, local_point_mm (in that part coordinates), kind: edge}, reverse. kind circular: seeds, count, axis = a cylindrical face or straight/circular edge {component, local_point_mm, kind}, total_angle_deg (default 360, equal spacing), reverse. Verifies the number of new instances and that no mate broke, otherwise deletes the pattern. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `kind` | `linear` \\| `circular` | yes |  |
| `seeds` | array of string | yes |  |
| `count` | integer (>= 2, <= 500) | yes |  |
| `spacing_mm` | number (> 0, <= 100000) |  |  |
| `direction` | object |  |  |
| `axis` | object |  |  |
| `total_angle_deg` | number (> 0, <= 360) |  |  |
| `reverse` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_component_solving`

Make a TOP-LEVEL, resolved SUBASSEMBLY component flexible (its own mates solve in the top assembly, so its parts can move — e.g. a cylinder whose piston slides) or rigid again. Keeps and verifies suppression, visibility, configuration, BOM and envelope settings. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `component` | string | yes |  |
| `solving` | `flexible` \\| `rigid` | yes |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_coordinate_system`

kind circle_center puts the origin at the centre of the circular edge (hole) through local_point_mm; axes {x,y} orients it freely (e.g. exam drawings with a rotated system). List, create or delete coordinate systems in a managed part or assembly. Set the drawing ORIGEN without moving the assembly; pass the returned default name to sw_mass_check coordinate_system. Origin: point_mm in model coordinates, or local_point_mm in a part; in assemblies also give component and kind vertex\|edge\|face (point in PART coordinates, on exactly one entity). Axes default to model X/Y/Z; flip_x/y/z reverse them (unsupported combinations fail verification and are removed). Numerical origins are NOT linked to geometry and do NOT follow moving components. Optional linked:true requires a vertex and creates an associative origin; axes are checked against model axes at creation. Origin and axes are verified after rebuild; failed creations are deleted, never suppressed. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `action` | `list` \\| `create` \\| `delete` | yes |  |
| `name` | string |  |  |
| `point_mm` | array of number (3) |  |  |
| `local_point_mm` | array of number (3) |  |  |
| `component` | string |  |  |
| `kind` | `vertex` \\| `edge` \\| `face` \\| `circle_center` |  |  |
| `linked` | boolean |  |  |
| `flip_x` | boolean |  |  |
| `flip_y` | boolean |  |  |
| `flip_z` | boolean |  |  |
| `axes` | object |  | Directions of the new X and Y axes in the document (assembly) frame; Z = X cross Y. Verified exactly after creation. Not with linked/flip_*. |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_delete_mate`

Delete assembly mates by exact name (from sw_mates list) and verify they are gone. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `names` | array of string | yes |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_edit_mate`

Edit an existing assembly mate WITHOUT deleting it: distance_mm (distance mate), angle_deg (angle mate), flip_dimension (side of a distance/angle), align aligned\|anti_aligned\|closest (distance, angle, concentric, coincident, parallel), lock_rotation (concentric). Reverted automatically if the mate ends with an error; returns moved_components so you can check the result. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `name` | string | yes |  |
| `distance_mm` | number (>= 0, <= 100000) |  |  |
| `angle_deg` | number (>= 0, <= 360) |  |  |
| `flip_dimension` | boolean |  |  |
| `align` | `aligned` \\| `anti_aligned` \\| `closest` |  |  |
| `lock_rotation` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_explode`

Exploded view (vista explosionada) of the active configuration of a managed assembly. action create: steps [{components, direction X\|Y\|Z (assembly axes) or a straight edge / planar face {component, local_point_mm, kind}, distance_mm, reverse}] in order; replace=true rebuilds an existing one; each step is verified (its components must move exactly distance_mm) and a failure removes the whole exploded view; it is left collapsed unless keep_exploded. action list \| show \| collapse \| delete. Save the assembly before showing it in a drawing. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `action` | `create` \\| `list` \\| `show` \\| `collapse` \\| `delete` | yes |  |
| `steps` | array of object |  |  |
| `replace` | boolean |  |  |
| `keep_exploded` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_find_faces` (read-only)

Read-only: faces of an assembly component described like the drawing says, instead of a point: kind cylinder (diameter_mm, axis) or plane (normal outward, offset_mm), near_mm (PART coordinates) to rank, tol_mm (default 0.02). Descriptions instead of numbers (v3.11): extreme +z (top face), inclined, feature name, pick largest\|smallest\|outermost. Returns candidates with an interior local_point_mm on that face only. In sw_assembly_build plans use {component, find:{...}} or intents (insert/face_to_face/flush/coaxial).

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `component` | string |  | Omit to search every component in one call |
| `kind` | `cylinder` \\| `plane` |  |  |
| `diameter_mm` | number (> 0) |  |  |
| `axis` | array of number (3) |  |  |
| `normal` | array of number (3) |  |  |
| `offset_mm` | number |  |  |
| `near_mm` | array of number (3) |  |  |
| `tol_mm` | number (> 0, <= 10) |  |  |
| `extreme` | `+x` \\| `-x` \\| `+y` \\| `-y` \\| `+z` \\| `-z` |  | v3.11 the outermost plane facing that part axis (+z = the top face) |
| `inclined` | boolean |  | v3.11 only faces NOT aligned with a part axis (chamfers, sloped faces, inclined holes) |
| `feature` | string |  | v3.11 only faces made by this feature (tree name) |
| `pick` | `largest` \\| `smallest` \\| `outermost` |  | v3.11 order the matches and take the first: by area, or largest diameter / farthest plane |

### `sw_find_origin`

The drawing gives a center of mass but not where its origin is nor how its axes point: tries every component origin and every hole/shaft axis point with the 24 axis-aligned orientations and ranks them by how well they reproduce center_of_mass (length_units, default in). Returns best, runner-up error and top 8; create:true makes that coordinate system and re-checks the CM (unsaved until sw_save); it refuses when the best error exceeds max_error (default 0.5 percent of the CM distance) or when another system ties (accept_ambiguous:true to create anyway). Several drawing CMs at once: center_of_mass [[x,y,z],[x,y,z]] (faces read once).

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `center_of_mass` | array of number or array of number (3) | yes |  |
| `length_units` | `mm` \\| `cm` \\| `m` \\| `in` or array of `mm` \\| `cm` \\| `m` \\| `in` |  |  |
| `mass_units` | `g` \\| `kg` \\| `lb` |  |  |
| `holes` | boolean |  |  |
| `create` | boolean |  |  |
| `accept_ambiguous` | boolean |  |  |
| `max_error` | number (> 0) |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_insert_component`

Insert a part or subassembly (absolute path) into an assembly with its ORIGIN at position_mm (default 0,0,0, no rotation; optional rigid transform ArrayData 16 in SI overrides position, configuration selects the referenced configuration); fixed=true fixes it (use for the base component). Returns the component name (e.g. Abrazadera-1).

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `path` | string | yes |  |
| `position_mm` | array of number (>= -10000, <= 10000) (3) |  |  |
| `fixed` | boolean |  |  |
| `transform` | array of number (16) |  |  |
| `configuration` | string |  |  |
| `fit_box` | object |  | v3.11 place by the component box: along axis (assembly x\|y\|z) the component (with its rotation) spans from_mm..to_mm; its length must match (tolerance_mm, default 0.05) or nothing is inserted. Replaces that coordinate of position_mm/transform. |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_insert_components`

v3.11 several components in ONE call (no full tree per insert): items [{path, position_mm \| transform \| fit_box, fixed, configuration}]. Returns each component name, the assembly mass and center of mass. If one item fails, the ones this call inserted are removed. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `items` | array of object | yes |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_interference`

Detect interferences in a managed ASSEMBLY: count, total volume mm^3 and component pairs. The SolidWorks interference manager can move under-defined components, so every component transform is saved before and restored after. Never saves. If anything moved, the result says so: do not save; close without saving and resume. treat_coincidence defaults false; max_pairs limits the listed pairs (default 200). Each pair explains itself: kind (overlap = one part inside another, reproducible from the drawing; sliver or tiny = near-zero clearance or a part shifted hundredths of mm, fragile; fastener), thickness_mm, box_mm, center_mm. Do not change geometry or mates to chase fragile reference values. expected_count (the number the teacher gives) adds count_matches and count_hint with where to look.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `treat_coincidence` | boolean |  |  |
| `expected_count` | integer (>= 0, <= 1000) |  |  |
| `max_pairs` | integer (>= 1, <= 1000) |  |  |

### `sw_mass_override`

Override the mass (and optionally the center of mass, in mm in this document coordinates) of a part or assembly, ONLY when the drawing specifies it (e.g. a note "Ensamblaje 1: Masa 50 g, Centro de masa (15,20,25)"). Never to hide a modelling error. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `mass_g` | number (> 0, <= 1000000) | yes |  |
| `center_of_mass_mm` | array of number (>= -10000, <= 10000) (3) |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_mates`

Managed ASSEMBLY mates. action=list returns every mate with type, components, suppressed state, error code and whether it references assembly-level geometry (planes, origin or assembly sketches such as layout sketches; these anchor components and block moving the whole assembly), plus fixed components and counts; only_problems filters to errors and assembly-geometry mates. action=suppress\|unsuppress changes the named mates (all names must exist or nothing changes), rebuilds and returns the problem summary. Changes are unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `action` | `list` \\| `suppress` \\| `unsuppress` | yes |  |
| `names` | array of string |  |  |
| `only_problems` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_move_component`

Place an UNDER-DEFINED assembly component: its origin at position_mm and rotation rotation_deg [rx,ry,rz] (world X then Y then Z), or axes = the component X,Y,Z unit axes in world coordinates (9 numbers, as in sw_inspect transforms). Use it to pre-orient a part before mating (so closest alignment picks the right side) or to drive a free degree of freedom. Reports held_by_mates when existing mates pull it back. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `component` | string | yes |  |
| `position_mm` | array of number (>= -100000, <= 100000) (3) | yes |  |
| `rotation_deg` | array of number (>= -360, <= 360) (3) |  |  |
| `axes` | array of number (>= -1, <= 1) (9) |  |  |
| `allow_fixed` | boolean |  | v3.11: move a FIXED top-level component (it is unfixed, placed and fixed again) |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_replace_component`

Replace a TOP-LEVEL component of a managed assembly with another file of the same kind (part→part, assembly→assembly), keeping and re-attaching its mates; all_instances replaces every instance of the old file; configuration picks one of the new file. Refuses when the old or new file has unsaved changes (SolidWorks may close it). Verifies exactly which instances changed; a partial replace blocks saving. Reports mates that could not re-attach (mates_with_new_errors). Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `component` | string | yes |  |
| `new_path` | string | yes |  |
| `all_instances` | boolean |  |  |
| `configuration` | string |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

## Drawings and reading drawings

### `sw_answer_sheet`

Exam answers ready to copy: total mass and the center of mass in EVERY coordinate system of the model (default all, in tree order Sistema de coordenadas1, 2...; or coordinate_systems), in mass_units (default lb) and length_units (default in), rounded half-up to decimals (default 4), as text lines plus the raw values. Warns when a part has no material, a mass override, is hidden or suppressed, or when there is no coordinate system (the CM would come from the model origin). set_document_units also sets the units of Propiedades fisicas in the document (unsaved until sw_save). Writes a copy to generated/answers. Read-only otherwise, except create: a list of systems to create first (origin point_mm in model coordinates, or component + local_point_mm + kind vertex\|edge\|face\|circle_center; axes {x, y} as the drawing shows them, e.g. {x:"+Y", y:"+Z"}; label as the drawing names it), then the answers come in exactly those (unsaved until sw_save).

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `create` | array of object |  |  |
| `mass_units` | `g` \\| `kg` \\| `lb` |  |  |
| `length_units` | `mm` \\| `cm` \\| `m` \\| `in` |  |  |
| `decimals` | integer (>= 0, <= 8) |  |  |
| `coordinate_systems` | array of string |  |  |
| `include_model_origin` | boolean |  |  |
| `set_document_units` | boolean |  |  |
| `expected_materials` | array of object |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_balloons`

Automatic balloons (globos) with BOM item numbers on the assembly views of a managed drawing (views, default all assembly views of the active sheet), layout square\|circle\|top\|bottom\|left\|right. Skips views that already have balloons unless add_to_existing. Reports the balloons per view and BOM items left without a balloon; insert the BOM first (sw_bom) so numbers match. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `views` | array of string |  |  |
| `layout` | `square` \\| `circle` \\| `top` \\| `bottom` \\| `left` \\| `right` |  |  |
| `add_to_existing` | boolean |  |  |
| `auto` | boolean |  | false: no automatic balloons, only fill_missing |
| `fill_missing` | boolean |  | BOM items with no balloon anywhere on the sheet get one by hand on the first given view where an edge of that part is visible |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_bom`

Bill of materials (lista de materiales / BOM) on a managed DRAWING. v3.36 action delete {bom: table name from action read}: removes that BOM or weldment cut list. action insert: on an assembly view (view, default the first assembly view) with type top_level\|parts_only\|indented, template (absolute .sldbomtbt, default SolidWorks bom-standard), position_mm [x,y] = its top-left corner on the sheet (default 20 mm inside the top-left corner; use_format_anchor=true uses the sheet format BOM anchor if it has one), and extra columns [{title, property}] linked to properties such as SW-Material, SW-Mass or the parts own custom properties. action read: every BOM of every sheet with its model, configuration, cells, item numbers, files and layout (text height, column widths, row heights, anchor, position). v3.28 action format: a BOM already placed (bom = its name from read, needed when the drawing has more than one): text_height_mm (also cells with their own format; it removes the fixed FONT size tag of the standard headers, strip_header_fonts false keeps it), column_widths_mm (one per column), row_height_mm and header_row_height_mm (default with text_height_mm: header 2.9 and rows 1.9 times the text height; rows grow where a text does not fit), position_mm = where the anchor corner goes, anchor top_left\|top_right\|bottom_left\|bottom_right (it leaves the sheet format anchor). Values are read back. v3.34 action cut_list: weldment cut-list table (Tabla de lista de cortes) on a PART view of a weldment (view, default the first part view), template (absolute .sldwldtbt, default english "cut list": ITEM NO., QTY., DESCRIPTION, LENGTH), position_mm = top-left corner (anchor top_right: that corner); read lists cut_lists too, and format works on them (bom = the table name). SW-Material / SW-Mass columns are written as values per row (instance configuration, mass per unit) because SolidWorks 2026 shows linked system properties as $PRP:; re-run after changing parts. A failure while adding columns removes the new BOM. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `action` | `insert` \\| `read` \\| `format` \\| `cut_list` \\| `delete` | yes |  |
| `bom` | string |  |  |
| `text_height_mm` | number (>= 0.5, <= 20) |  |  |
| `column_widths_mm` | array of number (>= 1, <= 2000) |  |  |
| `row_height_mm` | number (>= 1, <= 100) |  |  |
| `header_row_height_mm` | number (>= 1, <= 100) |  |  |
| `strip_header_fonts` | boolean |  |  |
| `view` | string |  |  |
| `type` | `top_level` \\| `parts_only` \\| `indented` |  |  |
| `template` | string |  |  |
| `position_mm` | array of number (>= -10000, <= 10000) (2) |  |  |
| `anchor` | `top_left` \\| `top_right` \\| `bottom_left` \\| `bottom_right` |  | insert: top_left or top_right (position_mm is that corner; top_right keeps a wide BOM inside the sheet). format: any corner |
| `drop_empty_columns` | boolean |  |  |
| `use_format_anchor` | boolean |  |  |
| `columns` | array of object |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_create_drawing`

Create a native drawing with three standard orthographic views of a SAVED managed part/assembly using a DRWDOT template. Projection must be explicit. Does not add dimensions, tolerances or fill the title block; output needs drafting review.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `name` | string | yes |  |
| `template` | string | yes |  |
| `model_name` | string | yes |  |
| `projection` | `first_angle` \\| `third_angle` | yes |  |

### `sw_drawing_annotate`

Add the MODEL dimensions to drawing views (Insert Model Items: dimensions marked for drawing; include_unmarked adds the rest) and optional automatic center marks on holes (center_marks, slot_center_marks) and hole callouts (hole_callouts: one per Hole Wizard feature per view where the hole is seen end-on; include_cut_holes adds plain cut holes). views limits it to named views of the active sheet (default all). By default keeps each model dimension in only its first view (remove_repeated) and applies SolidWorks auto-arrange spacing (auto_arrange). Reports dimensions gained per view and any dimension still repeated. After importing, the sheet is supervised and fixed as in sw_drawing_dim_check (dimension_check in the result; check_layout false skips it). Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `check_layout` | boolean |  |  |
| `dimensions` | boolean |  |  |
| `include_unmarked` | boolean |  |  |
| `center_marks` | boolean |  |  |
| `slot_center_marks` | boolean |  |  |
| `remove_repeated` | boolean |  |  |
| `auto_arrange` | boolean |  |  |
| `hole_callouts` | boolean |  |  |
| `include_cut_holes` | boolean |  |  |
| `views` | array of string |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_drawing_dim_check`

v3.15 Supervise the dimensions of a managed DRAWING from their REAL geometry: texts over texts (text_overlap), a line of another dimension across a text (text_on_line), texts over a view, off the sheet, over the title block or a note, the same distance twice in a view (duplicate). line_across_view and repeated (same value, other geometry) are only reported. fix true: deletes the duplicates (delete_duplicates false keeps them), sets linear dimensions on tracks around their view (shortest nearest) and radial ones around their centre, moves a view without dimensions to the top-right corner if there is no room (arrange_views false keeps it), reads back and keeps only what really improved. Never saves; check with sw_preview, then sw_save. title_block_mm [x0,y0,x1,y1] overrides the zone deduced from the format.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `fix` | boolean |  |  |
| `sheet` | string |  |  |
| `delete_duplicates` | boolean |  |  |
| `arrange_views` | boolean |  |  |
| `margin_mm` | number (>= 0, <= 50) |  |  |
| `max_passes` | integer (>= 1, <= 8) |  |  |
| `title_block_mm` | array of number (4) |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_drawing_dim_organize`

v3.17 Leave on a part sheet the dimensions needed to make the part and no more, each one once, shared among the views. What it needs comes from the faces of the part, not from what the sheet happens to have: along each model axis the planes and the centres of what is round are points, and N points take N-1 dimensions, the total first; each size of round once with how many (4 X R5, 2 X diameter, R1 TYP); nothing for what comes by itself (the centre of a fillet, a round centred on a symmetric part, the sides of a tapered slot, said by the centres and radii of its ends, the twin on the other side of the middle, equal gaps between equal things, holes around a circle: their separation and the distance to the contour, or with no contour their separation and count unless a place is empty; a slanted face: its angle and the sharp corner it was drawn with; a chamfer: its length X 45°). Dimensions of the model go first; what no dimension says is made from the edges of the views and what SolidWorks measures decides; hand-made dimensions hanging from a sketch or the line of a section, not from the part, go away. sufficiency in the result: sufficient true (with these the part can be made), false (what is missing, by name) or null (faces that cannot be followed: check them by eye). Adds the front, top or side view if missing; adds a section view (hatching on solid, blank on hollow) through the largest hole or cut if the part has something hollow (section false skips it), along its line or out of it where there is room. reference_values [mm, degrees for angles]: the sizes of a reference drawing (sw_drawing_read), each as many times as it shows there. v3.37: the part views start without dimensions, then ONLY those sizes are shown, each as many times as listed; a size the model does not carry as a dimension is made on the sheet from the view edges (diameter or radius of a round, distance between two faces along a view axis, length of a slanted edge, angle between two edges), the slanted ones placed clear of the others; a diameter with no round under it is dropped; what cannot be made is reported. Sizes of construction geometry (centres of guide arcs of a surface) are not edges and stay unmade. A sheet with several parts only loses what repeats. v3.38 views: only these views are dimensioned (view names, flat for the flat patterns, folded for the other part views) and the rest keep theirs; without it a flat pattern view (sw_drawing_sheets add_view flat_pattern) is left alone, so dimension it in its own call with views [flat] and its own reference_values. Then arranges the sheet as sw_drawing_dim_check fix true does. Never saves; check with sw_preview, then sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `sheet` | string |  |  |
| `section` | boolean |  |  |
| `views` | array of string |  |  |
| `reference_values` | array of number |  |  |
| `margin_mm` | number (>= 0, <= 50) |  |  |
| `title_block_mm` | array of number (4) |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_drawing_dimension`

v3.10 Manual dimensions on a managed DRAWING view (Cota inteligente). action probe: the visible edges of sheet+view, each with an index, kind (line, circle, arc, curve), length or diameter, ends/centre in MODEL mm and on the SHEET mm (kind filters, max_edges limits). action add: edges = one index (length of a line, diameter/radius of a circle) or two (distance between lines, angle); type smart (default, SolidWorks picks), horizontal, vertical, diameter, radius, angle; position_mm = text position on the sheet (default 12 mm outside the edge); arc_end = from the rim of a circle instead of its centre. Returns the measured value (mm or deg). v3.11 action auto: for geometry without model dimensions (imported STEP/DXF), overall width and height from the outermost straight edges plus one diameter per distinct circle size (with its count). v3.17 action guided: what no edge can carry goes on a construction line of the view. guides = lines, each from the start or end (at) of a straight edge, turned turn_deg counter-clockwise on the sheet from the direction towards the other end of that edge, length_mm long; feet = one or two of { edge } or { guide }, with end start or end for that point instead of the whole line; type horizontal, vertical or angle; expect = the value the sheet must read (mm or deg) within tolerance, or line and dimension are removed: no value is ever written by hand. v3.39 v3.52 action leader_note {edges (1-2), text, position_mm, height_mm?}: a note with a leader to those edges (Tangent Faces / Caras tangentes of the exercise sheets). action bend_lines {expect, tolerance?, position_mm?}: on a flat-pattern view, dimensions the two bend lines (or a bend line and a straight edge parallel to it) that are expect mm apart, as sheet metal exercise sheets do; deleted if the sheet does not read expect. v3.42: when the same size is there twice (a symmetric flat), the pair nearest position_mm is taken, so give position_mm beside the one you want. Indexes are valid until the view or model changes. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `action` | `probe` \\| `add` \\| `auto` \\| `guided` \\| `bend_lines` \\| `leader_note` | yes |  |
| `text` | string |  | leader_note: the note text |
| `height_mm` | number (>= 1, <= 20) |  | leader_note: text height |
| `guides` | array of object |  | guided: the construction lines |
| `feet` | array of object |  | guided: what the dimension measures, an edge or one of the guides |
| `expect` | number (>= 0, <= 100000) |  | guided: the value the sheet must read |
| `tolerance` | number (> 0, <= 1) |  | guided: default 0.01 |
| `probe` | boolean |  | bend_lines: only list the bend lines and their gaps, dimension nothing |
| `max_circles` | integer (>= 1, <= 100) |  | auto: at most this many distinct circle sizes (default 12) |
| `sheet` | string | yes |  |
| `view` | string | yes |  |
| `kind` | `line` \\| `circle` \\| `arc` \\| `curve` |  |  |
| `max_edges` | integer (>= 1, <= 1000) |  |  |
| `arc_end` | array of `center` \\| `min` \\| `max` |  | add: per edge, measure a circle from its centre (default), near side (min) or far side (max): contour to hole |
| `edges` | array of integer (>= 0, <= 100000) |  |  |
| `type` | `smart` \\| `horizontal` \\| `vertical` \\| `diameter` \\| `radius` \\| `angle` |  |  |
| `position_mm` | array of number (>= -5000, <= 5000) (2) |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_drawing_edit`

v3.13 Clean up a managed DRAWING sheet. action list: every dimension of the sheet (sheet sketch and views) with value (mm or deg), view, text position text_mm on the sheet and colour (value, view, near_mm+radius_mm filter). move_text: moves the dimension text near near_mm (radius_mm, default 10; value narrows it) to to_mm. delete: deletes dimensions near near_mm (value narrows it), e.g. a bogus 90 deg angular shown as 1570.796. move_view: view by by_mm [dx,dy] or to to_mm (new centre). title_text: lists the title-block (sheet format) texts, or replaces find with replace (e.g. HOJA 1 DE 1 -> HOJA 1 DE 2). title_fields: ALWAYS use this (never sw_drawing_note) for title-block data: sets drawing properties, turns HOJA x DE y into automatic sheet number/total, adds fields [{text like $PRP:"Titulo", position_mm (top-left of the text), style_from, v3.35 height_mm and bold}] INSIDE the sheet format (v3.35 a field whose text is already there is moved/resized instead, so re-running fixes a layout), removes loose sheet notes listed in remove_loose on every sheet, and save_format_to (.slddrt in the drawing folder) saves that format and reloads it on every sheet so all sheets share one real sheet format. hide_construction: construction lines/points of the sheet and view sketches go to a hidden layer. black: every dimension (notes=true: also notes, not balloons) black for B&W drawings; color: the same with color "#RRGGBB" (e.g. #4169E1 royal blue); with texts, only the notes whose whole text is in the list (e.g. red part names), not dimensions. v3.28: delete also returns remaining (the dimensions left with their text positions now, since others can move). notes: the loose notes of the sheet and its views (not the sheet format texts, not balloons) with text, position_mm and text height; filters texts (whole text, any case), find (part of the text), near_mm + radius_mm (default 10), view. move_note: the notes found go to to_mm (only one may match) or move by by_mm. delete_note: deletes the notes found and returns the notes left. move_note and delete_note need texts, find or near_mm. All positions in sheet mm. v3.39 action zeros {trailing remove\|show\|smart\|standard, default remove}: trailing zeros of every dimension of the drawing (document option), so 120.00 reads 120 and 111.10 reads 111.1 as in the exercise PDFs. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `action` | `list` \\| `move_text` \\| `delete` \\| `move_view` \\| `title_text` \\| `title_fields` \\| `hide_construction` \\| `black` \\| `color` \\| `notes` \\| `move_note` \\| `delete_note` \\| `zeros` | yes |  |
| `trailing` | `remove` \\| `show` \\| `smart` \\| `standard` |  |  |
| `color` | string |  |  |
| `texts` | array of string |  |  |
| `sheet` | string | yes |  |
| `view` | string |  |  |
| `value` | number (>= -100000, <= 100000) |  | dimension value in mm (deg for angles) |
| `tolerance` | number (>= 0, <= 10) |  |  |
| `near_mm` | array of number (>= -5000, <= 5000) (2) |  |  |
| `radius_mm` | number (>= 0.1, <= 2000) |  |  |
| `to_mm` | array of number (>= -5000, <= 5000) (2) |  |  |
| `by_mm` | array of number (>= -5000, <= 5000) (2) |  |  |
| `find` | string |  |  |
| `replace` | string |  |  |
| `layer` | string |  |  |
| `notes` | boolean |  |  |
| `properties` | object |  |  |
| `fields` | array of object |  |  |
| `remove_loose` | array of string |  |  |
| `auto_sheet_numbers` | boolean |  |  |
| `save_format_to` | string |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_drawing_new`

Low-level, used by sw_assembly_drawing: empty drawing from a DRWDOT template with a width_mm x height_mm sheet, saved at an absolute path inside generated/drawings (never overwritten). v3.35 from_drawing (absolute .SLDDRW, e.g. the school title-block drawing): the new drawing starts as a COPY of it, with its sheets, sheet format, document settings and properties; the source is only read, never opened or changed; template and size are then not needed.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `path` | string | yes |  |
| `from_drawing` | string | yes |  |
| `template` | string | yes |  |
| `width_mm` | number (>= 50, <= 5000) | yes |  |
| `height_mm` | number (>= 50, <= 5000) | yes |  |

### `sw_drawing_note`

Text notes on the active (or named) sheet of a managed drawing, not attached to a view (never for title-block data such as title, drawing number or HOJA x DE y: those go in the sheet format with sw_drawing_edit title_fields): one note per line in lines, top-left at position_mm [x,y] from the sheet bottom-left, height_mm per line (default 3.5); each is read back. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `lines` | array of string | yes |  |
| `position_mm` | array of number (>= 0, <= 5000) (2) | yes |  |
| `height_mm` | number (>= 1, <= 20) |  |  |
| `sheet` | string |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_drawing_read` (read-only)

v3.8 action dimensions (PDF exported by SolidWorks, one page): for every linear dimension its direction (horizontal, vertical), its view (found from the geometry, no labels needed) and the TWO POINTS OF THE PART it measures (from_part_mm, to_part_mm from the lower-left corner of the view), checked against the scale of its view (voted by the dimensions; inches detected); radii and diameters with the centre of their circle in part mm (center_part_mm; a number next to a circle of that diameter is reported as a diameter even when the diameter symbol is drawn instead of written); angles with their vertex (vertex_part_mm) and the two ray directions; the title block material clean (materials[0].raw, ir_material); plus an annotated PNG with every dimension drawn in colour. Use it before modeling: it answers from where each dimension measures. START WITH action analyze (v3.6): the whole PDF in ONE call (all text, one render per page, every view found by its label cropped with its dimension candidates, key lines: mass, center of mass, interferences, materials, notes) or, for a phone photo, an enhanced image plus zoomed overlapping tiles (tiles 1-4 per side); cached by file content. v3.29: about 1-2 s per PDF (pdfium render, text and render at the same time, one image pass); the result says renderer and timing_s. DXF (v3.3): text gives texts, hole callouts inside block inserts (with the real Ø symbol) and DIMENSION entities whose value is RECOMPUTED from their definition points (dimensions[]). v3.9 DXF: dimensions gives the same records as for a PDF but EXACT (definition points, true value = sheet distance x DIMLFAC of its style, so a 1:4 view reads 150 and not 37.5), views found from the geometry (frame and title block set apart, SECCION/DETALLE labels, scale per view), and a PNG; render draws the DXF from its geometry (no page image). Prefer a DXF over a PDF when both exist. DWG must be exported to DXF first. Read objective drawing evidence without SolidWorks. info: pages, size, text/image presence; text: PDF words, estimated boxes in mm (top-left), dimension candidates requiring visual verification; render: PNG crop/zoom with optional coordinate grid. Never infers missing dimensions or physical scale.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `path` | string | yes |  |
| `page` | integer (>= 1) |  |  |
| `action` | `info` \\| `text` \\| `render` \\| `analyze` \\| `dimensions` | yes |  |
| `tiles` | integer (>= 1, <= 4) |  |  |
| `crop` | boolean |  |  |
| `region_mm` | array of number (>= 0) (4) |  |  |
| `region_px` | array of number (>= 0) (4) |  |  |
| `width_px` | integer (>= 1, <= 3000) |  |  |
| `grid` | boolean |  |  |

### `sw_drawing_sheets`

Sheets of a managed DRAWING. action list. v3.50 action replace_model {sheet, model_path, old_model? \| views?}: the views show another model file (Reemplazar modelo) keeping place, scale and dimensions where the faces match; use it after rebuilding a part in a clean file. v3.36 action delete_view {sheet, view}: removes one view (with its dimensions) from the sheet. v3.38 action bend_table {sheet, view (a flat-pattern view), position_mm (top-left corner), start_value 1\|A, template?, text_height_mm (default 2.5), replace (true redoes an existing one), keep_fixed_face (the "Cara fija" note the table drops goes to a hidden non-printing layer unless true), bend_notes (true keeps the tags 1, 2, 3... on the bend lines; default hides them)}; returns thickness_mm of the sheet metal: the bend table (ID, direction, angle, radius) of that flat view. v3.39 action bend_notes {sheet, view (a flat-pattern view), show (default true), remove_table}: shows or hides the bend notes (DOWN 90 R 1.5) of a flat view without a bend table, as some exercise sheets show them; remove_table true also deletes the bend table of that view (a sheet redone without one). v3.49: note_height_mm (1-10) sets the text height of those notes so they fit on the bend lines; spanish (default true) rewrites an English UP/DOWN note as HACIA ARRIBA/HACIA ABAJO; line_style dashed\|phantom\|solid sets the bend-line font of the drawing (dashed bend lines as on the exercise sheet). v3.43 action bend_tags {sheet, view (flat view with a bend table), flip?, rename?}: with nothing else it reads the table rows (tag, direction, angle, radius) and the bend lines left to right (bottom to top) with the tag on each; flip true\|false shows the flat from the other side (UP and DOWN swap); rename {old: new} rewrites tags so they read like the exercise sheet, then sorts the rows by tag. action add (new sheet) / setup (existing sheet): name, size A4\|A3\|A2\|A1\|A0\|letter\|tabloid or width_mm+height_mm, orientation landscape\|portrait, first_angle (default true, ISO), and the title block / sheet format from format_path (.slddrt) or COPIED from another drawing with format_from_drawing (+format_sheet) — that drawing is only opened read-only, never modified; the sheet scale stays 1:1. action activate: name. v3.35 action rename: name -> new_name. action properties: values {name: text} = drawing custom properties shown by title-block notes. action add_view: model_path (part/assembly), view_orientation isometric\|front\|top\|right\|back\|bottom\|left (v3.48 or named_view: a custom named view saved in the model, e.g. by the worker op named_view, to draw the part from the side an exercise sheet shows it), position_mm [x,y] on the sheet, scale (decimal, 0.5 = 1:2), display shaded\|hidden_lines_removed\|hidden_greyed\|wireframe, exploded (assembly exploded view, re-linked so it really shows exploded), on sheet (default active). v3.28 action logos: logos [{file, box_mm:[x,y,width,height]}] puts pictures (png, jpg, bmp, gif, tif) INSIDE the sheet format, each fitted in its box with its proportion and centred (box in sheet mm, x/y = lower-left corner), on sheet (default active). It deletes the construction line that Insert Sketch Picture leaves (it prints in the PDF), re-reads every picture with a fresh handle and puts back any that a later insert moved; a logo already in its box is not inserted again; two logos with the same proportion go in separate calls. Save the format for other drawings with sw_drawing_edit title_fields save_format_to. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `action` | `list` \\| `add` \\| `setup` \\| `activate` \\| `rename` \\| `properties` \\| `add_view` \\| `delete_view` \\| `replace_model` \\| `logos` \\| `bend_table` \\| `bend_notes` \\| `bend_tags` | yes |  |
| `show` | boolean |  |  |
| `flip` | boolean |  |  |
| `rename` | object |  |  |
| `remove_table` | boolean |  |  |
| `start_value` | string |  |  |
| `text_height_mm` | number (>= 1, <= 10) |  |  |
| `note_height_mm` | number (>= 1, <= 10) |  |  |
| `spanish` | boolean |  |  |
| `line_style` | `dashed` \\| `phantom` \\| `solid` |  |  |
| `show_types` | boolean |  | v3.50 bend_notes with line_style: clears View > Hide All Types of the drawing, which also hides the bend lines |
| `replace` | boolean |  |  |
| `keep_fixed_face` | boolean |  |  |
| `bend_notes` | boolean |  |  |
| `template` | string |  |  |
| `view` | string |  |  |
| `new_name` | string |  |  |
| `logos` | array of object |  |  |
| `name` | string |  |  |
| `size` | `A4` \\| `A3` \\| `A2` \\| `A1` \\| `A0` \\| `letter` \\| `tabloid` |  |  |
| `width_mm` | number (>= 50, <= 5000) |  |  |
| `height_mm` | number (>= 50, <= 5000) |  |  |
| `orientation` | `landscape` \\| `portrait` |  |  |
| `first_angle` | boolean |  |  |
| `format_path` | string |  |  |
| `format_from_drawing` | string |  |  |
| `format_sheet` | string |  |  |
| `values` | object |  |  |
| `sheet` | string |  |  |
| `model_path` | string |  |  |
| `view_orientation` | `isometric` \\| `front` \\| `top` \\| `right` \\| `back` \\| `bottom` \\| `left` |  |  |
| `named_view` | string |  |  |
| `position_mm` | array of number (>= -5000, <= 5000) (2) |  |  |
| `scale` | number (> 0, <= 100) |  |  |
| `display` | `shaded` \\| `hidden_lines_removed` \\| `hidden_greyed` \\| `wireframe` |  |  |
| `exploded` | boolean |  |  |
| `flat_pattern` | boolean |  | v3.9: add_view of the FLAT PATTERN of a sheet metal part (vista desplegada) with bend lines |
| `hide_bend_lines` | boolean |  |  |
| `old_model` | string |  | v3.50 replace_model: only the views that show this model |
| `views` | array of string |  | v3.50 replace_model: these views (default: every view of the sheet, or those of old_model) |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_drawing_views`

DRAWING sheets and views. action=list: every sheet (size mm, sheet scale) with its views (model, orientation, scale, display mode, exploded, outline mm, dimension/balloon/note counts). action=set: on one sheet+view change scale (decimal, e.g. 0.25 = 1:4), display (shaded = mode 3 with edges, hidden_lines_removed, hidden_greyed, wireframe) and/or center_mm [x,y] on the sheet; rotate_deg (v3.38) turns the view in the sheet plane (e.g. 90 lays a tall flat pattern down, as the exercise sheets draw it); attached dimensions and notes move and scale with the view. break_alignment true (v3.17) takes the view out of the line with its parent first, so center_mm can put it anywhere. action=fix_sheet_scale: set every sheet scale to 1:1 keeping each view scale (inserting views changes the sheet scale and shrinks frames/title blocks). action=section (v3.9): section view of sheet+view cut by a straight line, direction horizontal or vertical on the sheet, through_mm = a point in MODEL coordinates the cut passes through (e.g. a hole centre; default the middle of the view), label (default next free letter), position_mm of the new view on the sheet (default beside the parent), flip reverses the viewing direction. action=detail (v3.10): detail view (vista de detalle) of sheet+view: a circle of radius_mm (MODEL mm) around through_mm (MODEL point; default the middle of the view), magnified to scale (default twice the parent scale, e.g. 2 = 2:1), label (default next free letter), position_mm or the nearest free spot of the sheet. action=auxiliary (v3.46): auxiliary view (vista auxiliar) of sheet+view seen square to one straight edge (edge = index from sw_drawing_dimension probe), as exercise sheets draw an inclined flange (VIEW A); label, position_mm (default beside the edge), flip looks from the other side. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `action` | `list` \\| `set` \\| `fix_sheet_scale` \\| `section` \\| `detail` \\| `auxiliary` | yes |  |
| `edge` | number (>= 0, <= 100000) |  |  |
| `radius_mm` | number (> 0, <= 10000) |  |  |
| `through_mm` | array of number (>= -100000, <= 100000) (3) |  |  |
| `direction` | `horizontal` \\| `vertical` |  |  |
| `label` | string |  |  |
| `position_mm` | array of number (>= -5000, <= 5000) (2) |  |  |
| `flip` | boolean |  |  |
| `sheet` | string |  |  |
| `view` | string |  |  |
| `scale` | number (> 0, <= 100) |  |  |
| `display` | `shaded` \\| `hidden_lines_removed` \\| `hidden_greyed` \\| `wireframe` |  |  |
| `center_mm` | array of number (>= -5000, <= 5000) (2) |  |  |
| `break_alignment` | boolean |  |  |
| `rotate_deg` | number (>= -360, <= 360) |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_measure_sheet`

Measurement sheet (ficha de medidas) of ONE part read from a drawing. Every entry needs its source: pdf_text (number read from the PDF text inside bbox_mm - re-checked against the PDF), vision (read on a sw_drawing_read render; bbox_mm/region_px is the evidence), derived (formula over other ids) or note. Never invent: unreadable = status blurry/missing WITHOUT value; values that disagree = contradictory with notes. SolidWorks draws the diameter/depth symbols as lines: take the number as pdf_text and set source.symbol to vision. validate: checks it, lists plan dimensions not used, writes generated\fichas\<part>.json/.md. compare_model (document_id of the part): matches each value against the model dimensions, body box (dims with overall x\|y\|z) and material.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string |  |  |
| `action` | `validate` \\| `compare_model` | yes |  |
| `sheet` | object | yes |  |
| `tolerance_mm` | number (> 0, <= 5) |  |  |
| `tolerance_deg` | number (> 0, <= 5) |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

## Verification, export and delivery

### `sw_appearance`

v3.14 Part-level color (MaterialPropertyValues) without touching geometry, mass or the tree. On a managed part: rgb [r,g,b] from 0 to 1 and specular 0..1 (default 0.6). On a managed assembly: parts [{component (name like Biela-1 or prefix Biela: every instance), rgb, specular?}] colors the part file behind each component (all its instances). Unsaved until sw_save (assembly: include_references=true). part-ir/1 also takes appearance {rgb, specular?}. v3.25 on a part: list_faces=true lists every face (solid or surface) with a point inside it and its normal; faces [{point_mm, rgb, specular?, transparency?}] colors single faces (transparency 0..1, e.g. a canopy) (e.g. a camouflage after sw_split_line), they win over the part color; each face is checked again after a full rebuild and one that lost its color is listed in not_kept. list_faces with probe_mm lists every face through that point with its stored color (diagnostic).

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `rgb` | array of number (>= 0, <= 1) (3) |  |  |
| `specular` | number (>= 0, <= 1) |  |  |
| `parts` | array of object |  |  |
| `faces` | array of object |  |  |
| `list_faces` | boolean |  |  |
| `max_faces` | integer (>= 1, <= 5000) |  |  |
| `probe_mm` | array of number (>= -100000, <= 100000) (3) |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_autosave`

v3.40 Autoguardado: every 5 minutes (SW_AUTOSAVE_MIN, 0 = off) the MCP saves a COPY of each document it has open with unsaved changes in generated\autosave\<file>\<file> autoguardado 1..3 (the oldest of the three is overwritten). The open document, its file and its save state are never changed, so a half-made model never replaces the real one. action now: copy them now. action list: the copies, when each was saved and when its original was last saved (a copy newer than the original holds work the original does not have; after a crash open it with sw_open_copy or copy it over the original).

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `action` | `now` \\| `list` |  |  |

### `sw_boundary`

v3.11 Recubrir por limite (Boundary boss/cut): like sw_loft but each profile influences the whole shape, giving smoother transitions; profiles = 2-10 closed sketches in order (different planes), guides = optional open sketches in the second direction that touch every profile; cut=true removes material; merge defaults true. Returns volume before/after. Unsaved until sw_save. v3.22 the boss is made with the boundary feature (measured 19896.13 mm3 for circles r10 and r15 40 apart); the boundary cut API removes nothing in SolidWorks 2026 SP3.2, so a cut is made as a loft cut through the same profiles and guides and the result says so in note.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `profiles` | array of string | yes |  |
| `guides` | array of string |  |  |
| `cut` | boolean |  |  |
| `merge` | boolean |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_combine`

v3.10 Combinar bodies of a multibody managed part (Insertar > Operaciones > Combinar). operation add (merge into one), subtract (main body minus tool bodies) or common (keep only the shared volume). Pick bodies by a point ON one of their faces (main_point_mm, tool_points_mm, part mm) or by index (main_index, tool_indexes, order of sw_inspect bodies). subtract needs the main body; tools default to every other body. add/common default to all bodies. Returns bodies and volume before/after. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `operation` | `add` \\| `subtract` \\| `common` | yes |  |
| `main_point_mm` | array of number (>= -100000, <= 100000) (3) |  |  |
| `main_index` | integer (>= 0, <= 10000) |  |  |
| `tool_points_mm` | array of array of number (>= -100000, <= 100000) (3) |  |  |
| `tool_indexes` | array of integer (>= 0, <= 10000) |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_compare_volume` (read-only)

Compare measured solid volume against a positive target in mm^3 with an explicitly supplied tolerance percent. Positive signed error means excess volume. Does not modify geometry or infer a permitted tolerance.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `target_mm3` | number (> 0, <= 1000000) | yes |  |
| `tolerance_percent` | number (>= 0, <= 100) | yes |  |

### `sw_export`

Export complete managed part/assembly to NEW STEP, STL, Parasolid or IGES, or drawing to PDF, DXF or DWG, in generated (sheet metal flat patterns: sw_sheet_metal export_flat). Uses current SolidWorks export preferences; STEP/Parasolid preferred for precise solids, STL is a mesh. Refuses overwrites. v3.28 pdf {high_quality (default true), dpi 72-1200 (default 600 or more with high_quality)}: a drawing PDF with sharp pictures (title-block logos); both SolidWorks preferences are set only for this export and put back (pdf_quality reports them). v3.29 STL keeps the MODEL coordinates (before it was moved to positive space), binary, mm, an assembly in one file; stl {translate_positive, deviation_mm 0.001-10 and angle_deg 0.5-45 (custom quality, finer is smaller), units mm\|cm\|m\|in\|ft, binary}; the result stl gives the quality used, preferences_restored and the written file read back (triangles, box_mm) to check the placement.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `pdf` | object |  |  |
| `stl` | object |  |  |
| `name` | string | yes |  |

### `sw_export_batch`

v3.9 Export several documents to several formats in ONE call: every document_id in document_ids to every format in formats (parts/assemblies: step, stl, x_t, igs; drawings: pdf, dxf, dwg; a format that does not apply to a document is skipped and reported). Files go to generated as <title>_<suffix>.<ext>, never overwritten.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_ids` | array of string | yes |  |
| `formats` | array of `step` \\| `stl` \\| `x_t` \\| `igs` \\| `pdf` \\| `dxf` \\| `dwg` | yes |  |
| `suffix` | string |  |  |

### `sw_feature_info` (read-only)

Read-only definition of one feature to understand a warning/error the API only reports as a code: type, error/warning, suppression, parents and children; extrusions: end conditions, depths, both directions, reverse, merge, thin, start (from), scope; sketches: what it sits on, status, segments, contours, construction count. v3.47 dimensions: every dimension of the feature (name for sw_set_dimension, value mm or deg).

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `name` | string | yes |  |

### `sw_geometry` (read-only)

Read faces, edges, circular radii and bounding boxes of a managed solid. Coordinates and radii are meters; face area is mm^2.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |

### `sw_inspect` (read-only)

Inspect managed document. Parts: volume mm^3, mass grams, material, mass override, body boxes meters, feature errors, sketch status including absorbed sketches, dimensions SI. Assemblies: components, fixed placements, volume and mass. Drawings: sheets and active sheet views. Missing material means mass uses default density.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |

### `sw_iso_check` (read-only)

v3.22 Does the part sit like the drawing isometric? Compares the lines of the isometric of the drawing (image_path: a PNG/JPG render or photo of the drawing, region_px the box around its isometric view) with the visible edges and outline of the part in the SolidWorks isometric, for the part as it is and turned or mirrored the 47 other ways along its axes. ok:false means another way matches better: best.drawing_up says which model axis the drawing shows up, best.sketch_planes on which plane each sketch had to go (Alzado, Planta, Vista lateral; reversed = flip it), mirrored that a sketch or feature went the wrong way round. Returns a picture: drawing \| part as it is \| best way. Run it after the first extrude and at the end. A shaded isometric (the usual drawing view) is read by where the shade jumps (drawing_mode). Without region_px a picture with several separate drawings (a whole sheet) gives doubtful with a warning, never a verdict. Changes nothing but the view.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `image_path` | string | yes |  |
| `region_px` | array of number (>= 0, <= 100000) (4) |  |  |
| `line_threshold` | integer (>= 1, <= 254) |  |  |

### `sw_mass_check` (read-only)

READ-ONLY mass and center-of-mass verification of a part or assembly (exam check: masa y centro de masa X,Y,Z). Reports mass, volume, density and center of mass in length_units mm\|cm\|m\|in and mass_units g\|kg\|lb, optionally relative to a coordinate_system of the model; compares with reference {mass, volume_mm3, center_of_mass [x,y,z]} from the drawing with mass_tolerance_percent (default 0.5 = user rule: under 0.5 % is not corrected) and, per center-of-mass component, com_tolerance_percent of the drawing value (default 0.5) OR com_tolerance absolute (default 0.05 mm in length_units), whichever is larger; lists every part (material, density, count, mass per instance, overrides, hidden/suppressed/lightweight) and possible causes of a difference (unit mix-up, origin offset, swapped axes, missing/extra parts, density a part would need, hidden components). expected_materials [{part, material}] checks each part against the drawing table material (Spanish or English SolidWorks library name, e.g. Hierro dúctil = Ductile Iron; same library id or density; a material of a custom .sldmat database in the registered material folders is ok when the part has exactly that name, checked against the density of its database). With no reference values (exam day) use it plus coordinate_system (sw_coordinate_system at the drawing ORIGIN). Never changes dimensions or materials to force a result.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `length_units` | `mm` \\| `cm` \\| `m` \\| `in` |  |  |
| `mass_units` | `g` \\| `kg` \\| `lb` |  |  |
| `coordinate_system` | string |  |  |
| `reference` | object |  |  |
| `mass_tolerance_percent` | number (> 0, <= 50) |  |  |
| `com_tolerance` | number (> 0, <= 1000) |  |  |
| `com_tolerance_percent` | number (> 0, <= 50) |  |  |
| `expected_materials` | array of object |  |  |

### `sw_pack_and_go`

Pack and Go a SAVED managed assembly or drawing into generated/packs/<folder_name> (flattened, includes referenced parts), then verify that every referenced file exists inside the package and optionally create <folder_name>.zip. Refuses existing destinations. Returns failures, missing references, sizes and how many stored last-saved paths still point elsewhere (informational; an isolated open loads from the package folder). v3.14 delivery: deliver_to (a NEW folder directly inside the user Downloads, never overwritten) packs it again there with main_name (new main file name) and rename {"old.SLDPRT":"new.SLDPRT"}, verifies every reference of the delivered main file is inside that folder by file name (v3.28: with the sources still open SolidWorks answers their in-memory paths, which gave a false ok:false; those go to stored_paths_pointing_elsewhere and open_with_same_name, informational), zip makes <deliver_to>.zip too, and open_visible closes the managed source (its document_id stops being valid; the same part names cannot be open twice) and opens the delivery visible and maximized (not a managed document), then checks what it loaded: isolated_open_verified, loaded_outside.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `folder_name` | string | yes |  |
| `zip` | boolean |  |  |
| `deliver_to` | string |  |  |
| `main_name` | string |  |  |
| `rename` | object |  |  |
| `open_visible` | boolean |  |  |

### `sw_part_diff` (read-only)

Read-only comparison of a managed PART against an original .SLDPRT (absolute path, opened read-only through a temporary copy): volume, mass, material, solid body count, solid box mm, features added/removed, combine operations (add/subtract) and every changed dimension (SI). Use it to prove what changed versus measured originals. Does not modify either file.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `original_path` | string | yes |  |

### `sw_part_stages`

v3.22 Save a part in steps for the student to finish by hand. Default three new files in generated: <name> 1 croquis (only the first sketch, dimensioned and shown), <name> 2 extrusion (everything before the first cut, hole, fillet, chamfer or shell) and <name> 3 terminada (the whole part). stages [{name, until}] chooses other steps (until = last tree feature kept; none = whole part). Each stage is a copy with the later features and their sketches deleted and the equations of deleted features removed, rebuilt clean and saved; the open part is not changed. copy_to (absolute folder) also copies the files there, never overwriting.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `stages` | array of object |  |  |
| `base_name` | string |  |  |
| `copy_to` | string |  |  |

### `sw_preview`

PNG preview(s) returned as images: a managed part/assembly in one or more standard views (views, default [iso]) or the whole current drawing sheet. v3.10 label_faces (parts): every visible face gets a number on the pictures and faces[] gives, per number, its kind (plane, cylinder...), area, diameter and point_mm, a point ON that face (part mm) to pass as face_point_mm / point_mm to other tools; hidden faces are not labelled. v3.21 planes, sketches, axes and origins are hidden in the pictures (show_references=true keeps them); v3.22 show_dimensions=true draws the sketch and feature dimensions, to check their layout; hide_bodies (body names) or hide_surfaces=true (every surface body, e.g. helper surfaces) hide bodies only for the pictures and are shown again after. Changes the view orientation; writes uniquely named files.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `views` | array of `iso` \\| `front` \\| `back` \\| `left` \\| `right` \\| `top` \\| `bottom` \\| `trimetric` \\| `dimetric` |  |  |
| `label_faces` | boolean |  |  |
| `max_labels` | integer (>= 1, <= 150) |  |  |
| `show_references` | boolean |  |  |
| `show_dimensions` | boolean |  |  |
| `hide_surfaces` | boolean |  |  |
| `hide_bodies` | array of string |  |  |

### `sw_section_area` (read-only)

v3.24 Read-only area of the cut of the solid by a plane (mm2), to compare a loft or a hook with the sections of the drawing, or find where mass is missing. Each section: plane_index (its plane; origin_mm moves the square along it) OR origin_mm + normal; size_mm keeps only a square of that side around the origin (one arm of the part). A COPY of every solid body is intersected with a thin temporary slab: nothing in the part changes. Returns area_mm2, pieces and the box of the cut.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `sections` | array of object | yes |  |
| `thickness_mm` | number (>= 0.01, <= 5) |  |  |

### `sw_session_recipe` (read-only)

v3.11 Record what this session does and turn it into a recipe the next chat can follow (MCP resource solidworks://recipe/<id>). start {name}: from now on every successful call that changes something is noted (inspections and previews are left out; document ids become file names). status: steps so far. export {id?, name?, description?, notes?, overwrite?, keep_recording?}: writes recipes/<id>.md with the steps (JSON arguments ready to reuse) and what failed. stop: discard the recording.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `action` | `start` \\| `status` \\| `stop` \\| `export` | yes |  |
| `name` | string |  |  |
| `id` | string |  |  |
| `description` | string |  |  |
| `notes` | string |  |  |
| `overwrite` | boolean |  |  |
| `keep_recording` | boolean |  |  |
| `restart` | boolean |  |  |

### `sw_surface`

v3.19 The Surfaces tab (Superficies), one action per call, on a managed part; points are part mm and pick the face (0.05 mm), edge (0.5 mm) or surface body they lie on. Make: extrude (sketch, depth_mm, mid_plane or depth2_mm, reverse, cap_ends; v3.20 end up_to_surface or offset_from_surface stops at the face through up_to_point_mm, offset_mm and offset_reverse for the offset), revolve (sketch with ONE construction line, angle_deg), planar (closed 2D sketch, inner loops make holes, or edge_points_mm: v3.30 one point on an open edge of a surface body, even a corner, takes its whole open boundary, so one point caps a loft end; a failure says how far the loop is out of plane), loft (profiles, up to 50 in order, guides, closed; v3.24 a guide can be {sketch, segments} and loft_check {profiles, guides} says, without building, whether each guide is one joined open chain and how far it passes from each profile (a failed loft with guides adds it to the error); v3.21 start_tangency and end_tangency none\|normal: two lofts that share a profile meet without a crease when both are normal there), sweep (profile, path, guides), offset (face_points_mm, distance_mm; 0 copies the face), ruled (edge_points_mm, distance_mm, ruled_type, angle_deg; v3.22 tangent works with the edges at mark 4, normal on an edge of a flat face is made as a wall extruded along the face normal, and on a curved edge that lies in a plane (a tube rim) as a flat band like radiate, on a part plane parallel to it, along the face normal first), fill (edge_points_mm of a closed boundary, form_solid, knit; v3.31 contact contact\|tangent\|curvature to the faces of those edges: tangent on a tube end makes a dome; v3.33 profiles = open sketches that close the boundary together with single edges, e.g. one seam edge plus two sketches), v3.22 boundary (Superficie limite: profiles = 2 or more sketches in order, open or closed, guides optional; or edge_points_mm, one point on each edge to join), radiate (edge_points_mm, tool_plane_index the plane it grows parallel to, distance_mm, reverse for the inner side, tangent_propagate; the API makes nothing, so the band is drawn: a plane through the edge, converted edges offset distance_mm, a planar surface), mid_surface (face_points_mm in pairs of facing faces of a solid, or none for every pair; position 0 to 1, default 0.5; chosen pairs of flat parallel faces or coaxial cylinders are made as an offset of the first face of each pair toward the second by position times the gap, otherwise every pair of that solid), freeform (face_point_mm, freeform_curves [{direction 0\|1, at 0..1, points [{at 0..1, offset_mm}]}]: the face is pushed by those points), flatten (Aplanar: face_points_mm, up_to_point_mm the vertex that stays, tears, accuracy). v3.23 Curves (Curvas): curve_points (Curva por puntos XYZ: points_mm in order, closed), curve_composite (Curva compuesta: curves = names of sketches or curves and/or edge_points_mm, touching end to end), curve_projected (Curva proyectada: sketch onto the faces at face_points_mm, reverse flips the direction; or onto_sketch, sketch on sketch); each returns curve with length_mm, closed and ends_mm, and its feature name works as the path of a sweep (run in SolidWorks); as a guide of loft or boundary it is not run yet. Edit: trim (keep_points_mm on each piece to keep; tool_points_mm, tool_sketch or tool_plane_index, or mutual=true; target_points_mm optional; v3.22 a plane also cuts a closed tube, along or across), untrim (face_point_mm), extend (edge_points_mm, distance_mm, linear), knit (body_points_mm or all surfaces, form_solid, gap_tolerance_mm), delete_face (face_points_mm, mode delete\|patch\|fill\|fill_tangent; points on every face of a surface body delete that body with Delete/Keep Body), delete_hole (edge_points_mm, one edge of each hole), replace_face (face_points_mm to replace, body_point_mm of the new surface). Solid: thicken and thicken_cut (body_point_mm, thickness_mm, side side1\|side2\|both, fill_volume), cut_with_surface (body_point_mm, reverse keeps the other side; v3.29 target_points_mm: a point ON a face of each solid to cut, so another body left whole on the removed side no longer makes it fail), v3.21 join (face_point_mm on the flat face where two solids touch, inside the contact area: a small square there, size_mm default 1, is thickened both ways thickness_mm default 0.2 and fuses them into one solid without adding volume; this replaces Combine, which surfaces-only refuses). inspect (read only) lists every surface body with its area and OPEN edges (where they are): a gap that keeps a knit from forming a solid shows there first. v3.26 hide / show (body_points_mm, a point on each surface body) hide or show surface bodies like Ocultar in the tree (helper surfaces), saved with the part; show also finds hidden ones. mode (on=true\|false) turns surfaces-only on for this document: until it is turned off, tools of the Features tab (extrude, cut, revolve, loft, sweep, boundary, shell, chamfer, patterns, mirror, hole wizard, rib, draft, dome, wrap, combine, part_build...) refuse it; sketches, reference geometry, curves, sw_fillet (Redondeo is also in the Surfaces tab), material, mass and save still work. A trim lists WARNING when a target came out whole. v3.22 a closed tube (a hole wall) trims with a plane (tool_plane_index), a sketch, or a planar tool surface that covers it; two closed tubes trim each other with mutual=true (split lines: each extruded tube projects its sketch onto the other, then the pieces without a keep point are deleted); mutual with only keep_points_mm uses the surfaces that hold them. If a closed tool still fails, knit without it and make that hole with thicken_cut of a planar disk. A knit with form_solid that leaves no solid is an error that lists the open edges. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `action` | `extrude` \\| `revolve` \\| `planar` \\| `loft` \\| `boundary` \\| `sweep` \\| `offset` \\| `ruled` \\| `fill` \\| `flatten` \\| `radiate` \\| `mid_surface` \\| `freeform` \\| `trim` \\| `untrim` \\| `extend` \\| `knit` \\| `delete_face` \\| `delete_hole` \\| `replace_face` \\| `thicken` \\| `thicken_cut` \\| `cut_with_surface` \\| `join` \\| `inspect` \\| `mode` \\| `curve_points` \\| `curve_composite` \\| `curve_projected` \\| `loft_check` \\| `hide` \\| `show` | yes |  |
| `on` | boolean |  |  |
| `sketch` | string |  |  |
| `profile` | string |  |  |
| `path` | string |  |  |
| `profiles` | array of string |  |  |
| `start_tangency` | `none` \\| `normal` |  |  |
| `end_tangency` | `none` \\| `normal` |  |  |
| `size_mm` | number (> 0, <= 100) |  |  |
| `guides` | array of string or object |  | v3.24 each guide is a sketch name OR {sketch, segments:[i...]}: those segments (indexes from sw_sketch) of a sketch become a new guide sketch on the same plane (Convert Entities), like picking a chain in the UI |
| `depth_mm` | number (> 0, <= 10000) |  |  |
| `depth2_mm` | number (> 0, <= 10000) |  |  |
| `mid_plane` | boolean |  |  |
| `reverse` | boolean |  |  |
| `cap_ends` | boolean |  |  |
| `end` | `blind` \\| `mid_plane` \\| `up_to_surface` \\| `offset_from_surface` |  |  |
| `up_to_point_mm` | array of number (>= -100000, <= 100000) (3) |  |  |
| `offset_mm` | number (>= 0, <= 10000) |  |  |
| `offset_reverse` | boolean |  |  |
| `closed` | boolean |  |  |
| `angle_deg` | number (>= -360, <= 360) |  |  |
| `distance_mm` | number (>= 0, <= 10000) |  |  |
| `thickness_mm` | number (>= 0, <= 10000) |  |  |
| `side` | `side1` \\| `side2` \\| `both` |  |  |
| `fill_volume` | boolean |  |  |
| `contact` | `contact` \\| `tangent` \\| `curvature` |  |  |
| `form_solid` | boolean |  |  |
| `knit` | boolean |  |  |
| `merge_faces` | boolean |  |  |
| `gap_tolerance_mm` | number (>= 0, <= 10) |  |  |
| `linear` | boolean |  |  |
| `mode` | `delete` \\| `patch` \\| `fill` \\| `fill_tangent` |  |  |
| `ruled_type` | `tangent` \\| `normal` \\| `tapered` \\| `perpendicular` \\| `sweep` |  |  |
| `tears` | boolean |  |  |
| `accuracy` | integer (>= 1, <= 100) |  |  |
| `tangent_propagate` | boolean |  |  |
| `position` | number (>= 0, <= 1) |  |  |
| `freeform_curves` | array of object |  |  |
| `mutual` | boolean |  |  |
| `points_mm` | array of array of number (>= -100000, <= 100000) (3) |  |  |
| `curves` | array of string |  |  |
| `onto_sketch` | string |  |  |
| `tool_sketch` | string |  |  |
| `tool_plane_index` | integer (>= 0, <= 50) |  |  |
| `face_point_mm` | array of number (>= -100000, <= 100000) (3) |  |  |
| `body_point_mm` | array of number (>= -100000, <= 100000) (3) |  |  |
| `face_points_mm` | array of array of number (>= -100000, <= 100000) (3) |  |  |
| `edge_points_mm` | array of array of number (>= -100000, <= 100000) (3) |  |  |
| `body_points_mm` | array of array of number (>= -100000, <= 100000) (3) |  |  |
| `keep_points_mm` | array of array of number (>= -100000, <= 100000) (3) |  |  |
| `tool_points_mm` | array of array of number (>= -100000, <= 100000) (3) |  |  |
| `target_points_mm` | array of array of number (>= -100000, <= 100000) (3) |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_topology` (read-only)

Inspect faces and unique edges with short-lived selection references. Coordinates are meters, areas mm^2. References are document-specific and expire after changes or a new topology query. Use these references for fillets, chamfers, threads and face sketches.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |

### `sw_tree_folder`

v3.25 Put named features of a managed part (reference planes, sketches...) in one folder of the FeatureManager tree (Carpeta1..., default name, nothing is renamed) so a model with many stations stays readable. SolidWorks folds only features that are next to each other in the tree: the error names what lies between. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `features` | array of string | yes |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_weldment`

v3.33 Piezas soldadas (weldments) on a managed part. action profiles: installed library (no standard = list standards; standard = its types; standard + type = its sizes). action member: Miembro estructural from the installed profile library, standard (folder, e.g. iso, ansi, DIN, GB), type (.sldlfp name, e.g. "square tube", "u", "l-e") and size (its configuration, e.g. "12", "40 x 40 x 4"; profile_path for a custom .sldlfp). groups [{sketches [names, 2D or 3D], segment_points_mm (a point ON each sketch segment, part mm; omitted = every non-construction segment of those sketches), angle_deg (profile rotation), mirror (none\|horizontal\|vertical), corner (miter default\|butt1\|butt2\|none), gap_mm}]; one group = one set of connected segments with the same corner treatment. connected simple\|coped. The profile is placed by its default pierce point unless the group gives locate (a named point of the profile box: center, top_center, bottom_center, left_center, right_center, top_left, top_right, bottom_left, bottom_right) or locate_mm [x,y] (a point of the profile sketch; action profile_points {feature} lists them) for Ubicar perfil. action trim: Recortar/extender, trim_points_mm (a point ON a face of each body to trim) against boundary_points_mm (bodies used as the boundary), end trim (default)\|miter\|butt1\|butt2, coped, gap_mm. action cut_list: updates the cut list and returns its items (quantity, description, length, angles, bodies) to compare with a drawing table. v3.34 action cut_list_props: items [{item (cut-list item name) or point_mm (a point ON a face of one of its bodies), properties {name: text}}] sets text properties of cut-list items, e.g. DESCRIPTION "BASE PLATE" and LENGTH "100X100X10" of plates that are not structural members (a property with the same name in any accent/case, e.g. Descripcion, is overwritten). member and trim also return the cut list. Everything this call creates is removed if it fails. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `action` | `profiles` \\| `member` \\| `trim` \\| `cut_list` \\| `cut_list_props` \\| `profile_points` | yes |  |
| `feature` | string |  | Optional for new features: omit it to keep the SolidWorks default tree name (features are never renamed). Required when referring to an existing feature or sketch. |
| `items` | array of object |  |  |
| `standard` | string |  |  |
| `type` | string |  |  |
| `size` | string |  |  |
| `profile_path` | string |  |  |
| `connected` | `simple` \\| `coped` |  |  |
| `groups` | array of object |  |  |
| `trim_points_mm` | array of array of number (>= -100000, <= 100000) (3) |  |  |
| `boundary_points_mm` | array of array of number (>= -100000, <= 100000) (3) |  |  |
| `end` | `trim` \\| `miter` \\| `butt1` \\| `butt2` |  |  |
| `coped` | boolean |  |  |
| `gap_mm` | number (>= 0, <= 1000) |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |

### `sw_wrap`

v3.11 Envolver: wrap a closed sketch onto a face of the part. sketch = sketch on a plane parallel or tangent to the face; face_point_mm = a point ON the target face (part mm, e.g. from sw_find_faces or sw_preview label_faces); type emboss (raised, default), deboss (engraved) or scribe (split lines only, no depth); depth_mm for emboss/deboss; reverse flips the side; method analytical (cylinders, cones, extruded faces; default) or spline (any face). Returns volume before/after. Unsaved until sw_save.

| Option | Type / values | Required | Notes |
|---|---|---|---|
| `document_id` | string | yes |  |
| `sketch` | string | yes | Optional for new features: omit it to keep the SolidWorks default tree name (features are never renamed). Required when referring to an existing feature or sketch. |
| `face_point_mm` | array of number (>= -100000, <= 100000) (3) | yes |  |
| `type` | `emboss` \\| `deboss` \\| `scribe` |  |  |
| `depth_mm` | number (> 0, <= 1000) |  |  |
| `reverse` | boolean |  |  |
| `method` | `analytical` \\| `spline` |  |  |
| `keep_broken` | boolean |  | Keep the result even if it breaks other features/mates (default: it is undone automatically and verified). sw_save then refuses to save until fixed. |
