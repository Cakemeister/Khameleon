/* -------------------------------------------------------------------------
*    __  __  _                                   _
*   | | / / | |__     ___    ________      __   | |    __     __     _____
*   |  / /  |  _  \  /   \  /  _   _ \   /`__'\ | |  /`__'\  /   \  |  _  |
*   |  \ \  | | | | |  O  | | | | | | | |  ___/ | | |  ___/ |  O  | | | | |
*   |_| \_\ |_| |_|  \_/|_| |_| |_| |_|  \___\  |_|  \___\   \___/  |_| |_|
*
*
*   Khameleon (c) 2006-2026  - Universal Arcade Cabinet Front End
*
*   Written by Cakemeister: cakemeister1467@gmail.com
*
*   Licensed under the GNU General Public License, version 3 or
*   (at your option) any later version.
*
*   See README.md and LICENSE for more information
*
* --------------------------------------------------------------------------
*/

using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Color = Khameleon.LibCore.Primitives.KHColor;
using PointF = Khameleon.LibCore.Primitives.KHPoint;
using RectangleF = Khameleon.LibCore.Primitives.KHRect;
using Khameleon.Common.Models3D;
using Khameleon.Ffmpeg;
using Khameleon.LibCore.Games;
using Khameleon.LibCore.Input;
using Khameleon.LibCore.Scene;
using Khameleon.LibCore.UI;
using Khameleon.LibCore.Images;
using SDL3;
using SDL = Khameleon.Backend.Sdl.Sdl3GpuDraw;
using Khameleon.LibCore.IO;

namespace Khameleon.Backend;

internal sealed partial class SdlGpuSceneRenderer
{
    private bool TryDrawModelShape(
        IntPtr renderer,
        UIShape shape,
        RectangleF bounds,
        Color fillColor,
        Color lineColor,
        bool forceWireframe,
        int firstSegmentDiagnostic)
    {
        if (!TryLoadShapeModel(shape, out string resolvedModelPath, out ModelMesh mesh, out bool modelPending))
        {
            // A model still being found or decoded on another thread draws nothing for now (not the fallback
            // cabinet, which would flash up for a frame or two).
            return modelPending;
        }

        bool resolved3ds =
            string.Equals(Path.GetExtension(resolvedModelPath), ".3ds", StringComparison.OrdinalIgnoreCase);
        int diagnosticEdgeCount = resolved3ds
            ? Math.Clamp(firstSegmentDiagnostic, 0, 6)
            : 0;
        bool drawWireframe = shape.IsWireframe || forceWireframe || diagnosticEdgeCount > 0;

        if (_loggedModelPaths.Add(resolvedModelPath))
        {
            int texturedMaterialCount = mesh.MaterialTextureFiles.Count(static fileName => !string.IsNullOrWhiteSpace(fileName));
            _logInfo($"Model loaded: {Path.GetFileName(resolvedModelPath)}, vertices={mesh.Vertices.Length}, triangles={mesh.Triangles.Length}, texturedMaterials={texturedMaterialCount}.");
        }

        // Per-stage timing for diagnosing model-render slowdowns (KHDEBUG_TIMING_TRACE=1) -- this is how
        // the ~1fps-on-high-poly-models regression was actually root-caused: draw-call batching alone
        // (see opaqueBatchesByTexture/opaqueFlatBatch below) barely moved FPS until this traced the real
        // dominant cost to List<T>.Sort on the full triangle list, not the draw calls themselves.
        bool timingTrace = Environment.GetEnvironmentVariable("KHDEBUG_TIMING_TRACE") == "1";
        System.Diagnostics.Stopwatch? sw = timingTrace ? System.Diagnostics.Stopwatch.StartNew() : null;
        if (!ModelProjection.TryProject(
                mesh,
                shape.SceneParams,
                shape.AspectConstraint,
                bounds,
                minimumCameraDistance: 900.0f,
                centerZScale: 0.25f,
                out ProjectedModelGeometry geometry))
        {
            return false;
        }
        long tProject = sw?.ElapsedMilliseconds ?? 0;

        // A line-only mesh (an OBJ made of `l` elements, such as models/default/default.obj, the wireframe
        // fallback for games without a model) has no surfaces to shade -- its edges are the whole model.
        if (mesh.Triangles.Length == 0)
        {
            DrawModelLines(renderer, mesh, geometry, lineColor, shape.SceneParams.Opacity);
            return true;
        }

        ModelMaterialRenderData[] resolvedMaterials = ResolveModelMaterialRenderData(renderer, resolvedModelPath, mesh, shape, out bool texturesPending);
        if (texturesPending)
        {
            // Its textures are still being decoded on other threads: draw nothing until all of them are ready,
            // rather than show it untextured for a few frames.
            return true;
        }

        long tMaterials = sw?.ElapsedMilliseconds ?? 0;
        if (!drawWireframe)
        {
            List<ModelRenderTriangle> renderTriangles = BuildModelRenderTriangles(
                mesh,
                geometry,
                fillColor,
                shape.SceneParams.Opacity,
                resolvedMaterials,
                _debugModels > 0 ? _logInfo : null);
            long tBuild = sw?.ElapsedMilliseconds ?? 0;

            SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
            // Every triangle used to go through DrawModelRenderTriangle individually -- one
            // SDL.RenderGeometry call (and, further down, one GPU pipeline+sampler bind and one indexed
            // draw call in Sdl3GpuDraw.Present) per triangle, with no batching at all. Fine for a
            // ~500-triangle cabinet; catastrophic for the corpus's high-poly models (many in the
            // 20,000-60,000 triangle range, mostly because Max2Obj fell back to dense .3ds-donor geometry
            // for an unsimulated modifier -- see Max2Obj's TryExportFrom3ds -- not because the real cabinet
            // is that complex): measured Phoenix (60,400 triangles) at ~1fps before this change.
            //
            // Fix: batch plain opaque textured triangles (no real texture alpha, no extra flat-color
            // fallback layer -- see the exclusion conditions below) into ONE combined vertex/index buffer
            // per texture, instead of one draw call per triangle. This is safe to do REGARDLESS of paint
            // order because real per-pixel GPU depth testing is already active for opaque model geometry
            // (confirmed in an earlier investigation) -- an opaque triangle's correct final visibility
            // doesn't depend on draw order, only on its depth value being written, which happens
            // regardless of which order same-depth-tested opaque triangles are submitted in. Batches are drawn FIRST so their depth is in the
            // buffer before anything order-sensitive below tests or blends against it. Triangles that need
            // real order (translucent-textured, or carrying the extra FillColor fallback layer) or have no
            // texture at all are left on the original untouched per-triangle path.
            //
            // Most of a high-poly model's triangles turn out to be UNTEXTURED flat-color fill, not
            // textured -- confirmed on Phoenix (60,400 triangles): only ~550 had a bound texture at all,
            // the other ~60,800 are flat-shaded (no material texture resolved for them). Those need their
            // own batch too, or the textured-only batching above barely moves the needle. Same safety
            // argument applies (opaque, real GPU depth test makes order irrelevant) -- batchable whenever
            // fully opaque (a tolerant FillColor.A >= 250, not a strict ==255 -- ScaleColor's own lighting
            // math routinely leaves shaded-but-fully-opaque triangles at alpha 252-254 due to float
            // rounding, so a strict check would exclude nearly everything, same class of bug as the
            // ResolveModelTextureFallbackData opacity scan fixed alongside this -- AND the shape's own
            // global opacity is ~1, since DrawGpuModelTriangle's per-triangle ApplyOpacity(color, opacity)
            // would otherwise still need to run per-triangle to get the right alpha).
            //
            // Partitioning BEFORE sorting (not after, as an earlier version of this fix did) matters on
            // its own: List<T>.Sort on ~60,000 ModelRenderTriangle values -- a fairly large struct, maybe
            // 100+ bytes -- was measured (KHDEBUG_TIMING_TRACE) at 165-230ms/frame by itself, the actual
            // dominant cost even after batching cut the draw-call count from ~60,000 to ~7 (FPS barely
            // moved past ~3-4 until this was fixed). Since only the small residual orderedTriangles group
            // (typically a few hundred triangles, not tens of thousands) genuinely needs real paint-order
            // sorting, sorting THAT instead of the full list up front cuts the sort's own cost by roughly
            // the same ~100x factor the draw-call batching already achieved.
            bool opaqueGlobalOpacity = shape.SceneParams.Opacity >= 0.999f;
            // A/B kill switch for diagnosing whether the batching below (which abandons paint-sorted draw
            // order for opaque triangles, relying on GPU depth testing instead) is the cause of a reported
            // visual regression -- KHDEBUG_DISABLE_BATCHING=1 forces every triangle through the original,
            // always-correct sorted per-triangle path.
            // REGRESSION FOUND AND REVERTED (default OFF): batching assumed real GPU depth testing alone
            // was sufficient to make opaque-triangle draw order irrelevant. Confirmed wrong via user report
            // (Zoo Keeper and ~15 other models showing missing/wrong-side panels, gaps, moving textures)
            // and an A/B test (KHDEBUG_DISABLE_BATCHING=0 vs =1 on Zoo Keeper: batching ON shows the
            // cabinet's entire lower panel missing/see-through; OFF shows it correctly). Root cause:
            // CompareModelRenderTrianglesForPaint / ResolveModelRenderTrianglePaintDepth (the CPU sort this
            // batching skips for opaque triangles) does more than order-independent depth comparison -- it
            // also biases textured triangles to sort after (paint over) coincident untextured ones, AND
            // falls back to SourceTriangleIndex as a deterministic tie-break for triangles at the exact
            // same resolved depth. GPU depth bias (ResolveModelTriangleDepthBias) reproduces the first part
            // but not the second: grouping by texture into a Dictionary and drawing DIFFERENT texture
            // groups in unspecified relative order breaks the deterministic tie-break for coincident
            // same-depth surfaces with different textures -- exactly the class of geometry (inner support
            // panels behind outer visible ones, etc.) this corpus has repeatedly turned out to have.
            // Re-enabled by explicit user instruction with the known missing-panel issue still open --
            // the plan is to fix the underlying coincident-depth tie-break directly (see the investigation
            // into decal/overlay objects losing depth ties to the plain body behind them, e.g. Zoo Keeper's
            // bezel, GTG's coinsides) rather than work around it by leaving batching off. KHDEBUG_DISABLE_BATCHING=1
            // still forces the original always-correct sorted per-triangle path if needed for A/B testing.
            bool batchingDisabled = Environment.GetEnvironmentVariable("KHDEBUG_DISABLE_BATCHING") == "1";
            // Two DIFFERENT textured objects can be genuinely coincident (an overlay/decal object modeled
            // flush against the plain body it sits on, e.g. Golden Tee Golf's "coinsides" side-art strip
            // against "gtg-cabinet") -- the "textured beats untextured" depth bias doesn't discriminate
            // between them since BOTH are textured, so the deciding factor for a depth TIE used to be
            // CompareModelRenderTrianglesForPaint's SourceTriangleIndex fallback (effectively: whichever
            // object appears later in the mesh's own face order draws last and wins the GPU depth tie).
            // Grouping into a bare Dictionary<IntPtr,...> and drawing groups.Values in Dictionary iteration
            // order (unspecified, not guaranteed to match insertion/mesh order) breaks that -- confirmed:
            // re-enabling batching without this exact fix reintroduced GTG's side art losing to the plain
            // cabinet body. Fix: track the order each texture is FIRST seen (which follows renderTriangles'
            // own mesh/source order, same signal the old SourceTriangleIndex tie-break used) and draw
            // batches in that order, not Dictionary enumeration order.
            Dictionary<IntPtr, List<ModelRenderTriangle>>? opaqueBatchesByTexture = null;
            List<IntPtr>? opaqueBatchTextureOrder = null;
            List<ModelRenderTriangle>? opaqueFlatBatch = null;
            List<ModelRenderTriangle> orderedTriangles = new(renderTriangles.Count);
            foreach (ModelRenderTriangle triangle in renderTriangles)
            {
                if (!batchingDisabled && triangle.Texture is not null && !triangle.TextureHasAlpha && triangle.FillColor.A == 0)
                {
                    opaqueBatchesByTexture ??= new();
                    opaqueBatchTextureOrder ??= new();
                    if (!opaqueBatchesByTexture.TryGetValue(triangle.Texture.Texture, out List<ModelRenderTriangle>? batch))
                    {
                        opaqueBatchesByTexture[triangle.Texture.Texture] = batch = new();
                        opaqueBatchTextureOrder.Add(triangle.Texture.Texture);
                    }
                    batch.Add(triangle);
                }
                else if (!batchingDisabled && triangle.Texture is null && triangle.FillColor.A >= 250 && opaqueGlobalOpacity)
                {
                    opaqueFlatBatch ??= new();
                    opaqueFlatBatch.Add(triangle);
                }
                else
                {
                    orderedTriangles.Add(triangle);
                }
            }
            // Find specific near-coincident triangle PAIRS across different opaque texture batches (a
            // decal flush-mounted against its own backing surface) and bias only those exact triangles.
            // See the REVERTED whole-batch-bias history further down: both prior attempts biased an
            // entire shared-texture BATCH, which leaks to unrelated geometry using that same texture
            // elsewhere on the model (confirmed corpus-wide front-cabinet-art-bleeding-onto-side-panels
            // regression). This is scoped to the SPECIFIC coincident triangle pair instead, per that
            // finding's own conclusion ("must be scoped to the SPECIFIC pair... not applied as a blanket
            // adjustment to an entire shared-texture batch") -- never attempted before now.
            //
            // The result is ACCUMULATED across frames rather than used as computed, because computing it
            // fresh every frame makes it unstable -- and an unstable bias is itself a flicker. Measured with
            // KHDEBUG_DECALBIAS=1 over a rotating capture: Aliens oscillates between 0, 2 and 4 biased
            // triangles from frame to frame (0 on 40 frames, 2 on 110, 4 on 24), and Golden Tee between 1
            // and 2 while exhausting the 200,000-comparison budget on 121 of 271 frames. A decal that gets
            // its 0.8 bias on one frame and not the next pops relative to its backing wall, which is
            // exactly the reported artwork flicker.
            //
            // Two things make it unstable: the scan walks batches in DRAW order, which the paint sort
            // rearranges as the camera moves, and it stops early once the comparison budget runs out, so
            // how far it gets varies too. Both are camera-dependent, but the pairs themselves are a
            // property of the MODEL -- a decal is flush against its backing whatever angle you view it
            // from. Keeping every pair ever found for this model converges after a few frames to the
            // stable superset and then never changes, which is the behaviour the bias needed all along.
            HashSet<int>? decalBiasedTriangles = opaqueBatchesByTexture is not null && opaqueBatchTextureOrder is not null && opaqueBatchTextureOrder.Count >= 2
                ? AccumulateDecalBiasedTriangles(FindNearCoincidentDecalTriangles(opaqueBatchTextureOrder, opaqueBatchesByTexture), resolvedModelPath)
                : null;
            // Diagnostic only, no behavior change: for the still-open decal/backing-panel depth-tie
            // flicker family (seen on Punch-Out!! side art; never reproducible in headless -mngwrite
            // capture, apparently tied to real interactive frame
            // timing) this logs, once per model, every opaque texture batch's draw order (which decides
            // who wins an EXACT depth tie -- see the batching comment above) alongside its real depth
            // range, so a live KHDemo session can be cross-checked against this instead of guessing. A
            // near-zero gap between two DIFFERENT textures' depth ranges is the structural signature of
            // this bug family (two objects modeled flush against each other); if their ranges don't
            // overlap at all, this specific pair isn't a tie candidate. Gated on KHDEBUG_TRACE_BATCH_ORDER
            // so it never fires unless explicitly asked for.
            if (opaqueBatchesByTexture is not null && Environment.GetEnvironmentVariable("KHDEBUG_TRACE_BATCH_ORDER") == "1" && _loggedBatchOrderModelPaths.Add(resolvedModelPath))
            {
                _logInfo($"Batch order trace for {Path.GetFileName(resolvedModelPath)} ({opaqueBatchTextureOrder!.Count} opaque texture batches, draw order = tie-break winner order):");
                foreach (IntPtr textureHandle in opaqueBatchTextureOrder)
                {
                    List<ModelRenderTriangle> batch = opaqueBatchesByTexture[textureHandle];
                    float minDepth = float.MaxValue, maxDepth = float.MinValue;
                    foreach (ModelRenderTriangle t in batch)
                    {
                        minDepth = Math.Min(minDepth, t.AverageDepth);
                        maxDepth = Math.Max(maxDepth, t.AverageDepth);
                    }
                    TextureEntry? sample = batch[0].Texture;
                    string size = sample is not null ? $"{sample.Width}x{sample.Height}" : "?";
                    _logInfo($"  texture=0x{textureHandle:X} size={size} triangles={batch.Count} depthRange=[{minDepth:F3},{maxDepth:F3}]");
                }
            }
            long tPartition = sw?.ElapsedMilliseconds ?? 0;
            // List<T>.Sort on the full ModelRenderTriangle struct (see its own definition -- 100+ bytes:
            // 3 positions, 3 UVs, 6 depth floats, a texture ref, colors, etc.) moves that whole struct on
            // every swap during the O(n log n) sort -- already identified via KHDEBUG_TIMING_TRACE as the
            // actual dominant per-frame cost on high-poly models, not the draw calls the batching above
            // fixed. This was always this expensive per element; what changed is how MANY elements land
            // here. Phoenix/Pleiades' "-red"
            // material's real opacity (0.9) is now correctly decoded, so those triangles correctly can't
            // join the opaque batches above (they need real translucency blend order) -- but that alone is
            // ~30,000 of their ~60,000 triangles, turning an already-expensive-per-element sort into a
            // real ~1fps regression. Same sort semantics as CompareModelRenderTrianglesForPaint (verified:
            // identical descending-bucket-then-ascending-SourceTriangleIndex order), computed differently:
            // each triangle's paint-depth bucket is computed ONCE here (the old comparator recomputed it
            // on every comparison, twice), and only a tiny (bucket, index) pair is what actually gets
            // moved during the sort -- not the 100+ byte struct -- with the real triangles gathered into
            // final order in one single linear pass afterward.
            int orderedCount = orderedTriangles.Count;
            int[] orderedSortIndex = new int[orderedCount];
            int[] orderedSortBucket = new int[orderedCount];
            for (int i = 0; i < orderedCount; i++)
            {
                orderedSortIndex[i] = i;
                orderedSortBucket[i] = QuantizePaintDepth(ResolveModelRenderTrianglePaintDepth(orderedTriangles[i]));
            }
            Array.Sort(orderedSortIndex, (a, b) =>
            {
                int bucketComparison = orderedSortBucket[b].CompareTo(orderedSortBucket[a]);
                return bucketComparison != 0
                    ? bucketComparison
                    : orderedTriangles[a].SourceTriangleIndex.CompareTo(orderedTriangles[b].SourceTriangleIndex);
            });
            List<ModelRenderTriangle> orderedTrianglesSorted = new(orderedCount);
            for (int i = 0; i < orderedCount; i++)
            {
                orderedTrianglesSorted.Add(orderedTriangles[orderedSortIndex[i]]);
            }

            orderedTriangles = orderedTrianglesSorted;
            long tSort = sw?.ElapsedMilliseconds ?? 0;
            if (timingTrace)
            {
                Console.Error.WriteLine($"TRACE timing: project={tProject}ms materials={tMaterials - tProject}ms build={tBuild - tMaterials}ms partition={tPartition - tBuild}ms sortOrdered({orderedTriangles.Count})={tSort - tPartition}ms (cumulative so far={tSort}ms)");
            }

            if (Environment.GetEnvironmentVariable("KHDEBUG_DEPTH_BY_TEXTURE") == "1" && opaqueBatchesByTexture is not null)
            {
                foreach (KeyValuePair<IntPtr, List<ModelRenderTriangle>> kv in opaqueBatchesByTexture)
                {
                    float minD = kv.Value.Min(t => t.AverageDepth), maxD = kv.Value.Max(t => t.AverageDepth), avgD = kv.Value.Average(t => t.AverageDepth);
                    TextureEntry tex = kv.Value[0].Texture!;
                    Console.Error.WriteLine($"TRACE depthByTexture: tex={kv.Key} size={tex.Width}x{tex.Height} count={kv.Value.Count} depth=[{minD:F3},{avgD:F3},{maxD:F3}]");
                }
            }
            if (opaqueBatchesByTexture is not null && opaqueBatchTextureOrder is not null)
            {
                // REVERTED: two attempts at a per-batch depth-bias tie-break (draw-order rank, then
                // triangle-count rank) both failed. The fundamental problem with ANY blanket per-TEXTURE-
                // BATCH bias is that it applies to that texture's geometry everywhere in the model, for
                // the entire draw call, regardless of whether a given pixel is anywhere near the specific
                // rival surface the bias was meant to help against. A small-triangle-count batch (e.g. a
                // marquee or CPO) biased forward to win its OWN decal-vs-wall tie will, at whatever rotation
                // angle its depth range happens to overlap a COMPLETELY UNRELATED batch elsewhere on the
                // cabinet (e.g. a side panel on the opposite side of the model), incorrectly paint over that
                // unrelated geometry too -- confirmed by the user as sporadic front-of-cabinet art (marquees,
                // CPOs) bleeding onto side panels corpus-wide, on MORE models than the original report
                // (matching the long-standing, previously-unresolved Galaga symptom). This is strictly worse
                // than the original narrow Arkanoid/Spy Hunter defect. Any future attempt at this class of
                // fix must be scoped to the SPECIFIC pair of near-coincident triangles/objects, not applied
                // as a blanket adjustment to an entire shared-texture batch.
                foreach (IntPtr textureKey in opaqueBatchTextureOrder)
                {
                    DrawModelRenderTriangleBatch(renderer, opaqueBatchesByTexture[textureKey], decalBiasedTriangles);
                }
            }
            if (opaqueFlatBatch is not null)
            {
                DrawModelRenderTriangleFlatBatch(renderer, opaqueFlatBatch);
            }
            // orderedTriangles is already stably sorted into its final, correct paint order -- it can't
            // be REGROUPED by texture (that would reorder translucent-vs-translucent draws across
            // different textures and break blending), but consecutive entries that already share the
            // same draw state (same texture, no extra FillColor layer -- OR both untextured) can be
            // merged into one combined-buffer draw call without changing that order at all, since a
            // run-length merge only combines what would already have been submitted back-to-back.
            // This is the same fix that took opaque geometry off one-draw-call-per-triangle, extended to
            // the translucent path that still needed it: a translucent-heavy model (e.g. Phoenix/Pleiades,
            // whose "-red" material's real 0.9 opacity, now correctly decoded, puts ~30,000 triangles on
            // this exact path) was still
            // issuing one SDL.DrawGPUIndexedPrimitives call per triangle (confirmed in Sdl3GpuDraw.Present:
            // binds are deduped for consecutive identical state, but the draw call itself never was).
            int orderedDrawIndex = 0;
            List<ModelRenderTriangle> runBuffer = new();
            while (orderedDrawIndex < orderedTriangles.Count)
            {
                ModelRenderTriangle first = orderedTriangles[orderedDrawIndex];
                if (first.Texture is not null && first.FillColor.A == 0)
                {
                    runBuffer.Clear();
                    runBuffer.Add(first);
                    int j = orderedDrawIndex + 1;
                    while (j < orderedTriangles.Count)
                    {
                        ModelRenderTriangle next = orderedTriangles[j];
                        if (next.Texture is null || next.Texture.Texture != first.Texture.Texture || next.FillColor.A != 0)
                        {
                            break;
                        }

                        runBuffer.Add(next);
                        j++;
                    }
                    DrawModelRenderTriangleBatch(renderer, runBuffer, decalBiasedTriangles);
                    orderedDrawIndex = j;
                }
                else if (first.Texture is null)
                {
                    runBuffer.Clear();
                    runBuffer.Add(first);
                    int j = orderedDrawIndex + 1;
                    while (j < orderedTriangles.Count && orderedTriangles[j].Texture is null)
                    {
                        runBuffer.Add(orderedTriangles[j]);
                        j++;
                    }
                    DrawModelRenderTriangleFlatBatch(renderer, runBuffer, shape.SceneParams.Opacity);
                    orderedDrawIndex = j;
                }
                else
                {
                    DrawModelRenderTriangle(renderer, first, shape.SceneParams.Opacity, decalBiasedTriangles);
                    orderedDrawIndex++;
                }
            }
            if (timingTrace)
            {
                Console.Error.WriteLine($"TRACE timing: draw={(sw!.ElapsedMilliseconds - tSort)}ms total={sw.ElapsedMilliseconds}ms");
            }

            DrawModelLines(renderer, mesh, geometry, lineColor, shape.SceneParams.Opacity);
            return true;
        }

        // Only needed for wireframe draws -- moved here (was unconditionally computed above, before the
        // !drawWireframe branch even though that branch always returns before reaching this point) since a
        // full clone + sort of every triangle in the model, thrown away unused whenever drawWireframe is
        // false (the common case), was silent wasted work on every single frame.
        ProjectedModelTriangle[] sortedTriangles = (ProjectedModelTriangle[])geometry.Triangles.Clone();
        Array.Sort(sortedTriangles, CompareProjectedModelTrianglesForPaint);
        DrawModelWireframe(
            renderer,
            geometry,
            sortedTriangles,
            lineColor,
            shape.SceneParams.Opacity,
            diagnosticEdgeCount);
        DrawModelLines(renderer, mesh, geometry, lineColor, shape.SceneParams.Opacity);
        return true;
    }

    // Draws a mesh's line elements as one-pixel edges in a single batched call. Brightness follows depth
    // (nearest edge full strength, farthest 45%) so a see-through wireframe still reads front-to-back while
    // it rotates. The edges carry their real camera depth, so a mesh's own solid surfaces (the default
    // model's screen and marquee) hide edges behind them but never edges in front of them; a small bias
    // toward the camera keeps an edge lying on a surface's border from z-fighting with that surface.
    private static void DrawModelLines(
        IntPtr renderer,
        ModelMesh mesh,
        ProjectedModelGeometry geometry,
        Color lineColor,
        float opacity)
    {
        if (mesh.Lines.Length == 0)
        {
            return;
        }

        float nearestDepth = float.MaxValue;
        float farthestDepth = float.MinValue;
        foreach (ModelLine line in mesh.Lines)
        {
            nearestDepth = Math.Min(nearestDepth, Math.Min(geometry.WorldPoints[line.A].Z, geometry.WorldPoints[line.B].Z));
            farthestDepth = Math.Max(farthestDepth, Math.Max(geometry.WorldPoints[line.A].Z, geometry.WorldPoints[line.B].Z));
        }

        float depthSpan = Math.Max(0.001f, farthestDepth - nearestDepth);
        // Half of one OUTPUT pixel, in scene units: a fixed one-unit quad is thinner than a pixel whenever
        // the window is smaller than the skin's logical resolution, and then breaks up into dashes.
        float halfWidth = 0.5f * SDL.GetLogicalUnitsPerPixel(renderer);
        SDL.Vertex[] vertices = new SDL.Vertex[mesh.Lines.Length * 4];
        int[] indices = new int[mesh.Lines.Length * 6];
        int vertexCursor = 0;
        int indexCursor = 0;
        foreach (ModelLine line in mesh.Lines)
        {
            PointF startPoint = geometry.ScreenPoints[line.A];
            PointF endPoint = geometry.ScreenPoints[line.B];
            if (!IsFinite(startPoint) || !IsFinite(endPoint))
            {
                continue;
            }

            Vector2 start = new Vector2(startPoint.X, startPoint.Y);
            Vector2 end = new Vector2(endPoint.X, endPoint.Y);
            Vector2 delta = end - start;
            if (delta.LengthSquared() < 0.0001f)
            {
                delta = Vector2.UnitX;
            }

            Vector2 normal = Vector2.Normalize(new Vector2(-delta.Y, delta.X)) * halfWidth;
            float startDepth = geometry.WorldPoints[line.A].Z;
            float endDepth = geometry.WorldPoints[line.B].Z;
            SDL.FColor startColor = ResolveModelLineColor(lineColor, opacity, startDepth, nearestDepth, depthSpan);
            SDL.FColor endColor = ResolveModelLineColor(lineColor, opacity, endDepth, nearestDepth, depthSpan);
            int first = vertexCursor;
            vertices[vertexCursor++] = CreateModelLineVertex(start + normal, startColor, startDepth);
            vertices[vertexCursor++] = CreateModelLineVertex(end + normal, endColor, endDepth);
            vertices[vertexCursor++] = CreateModelLineVertex(end - normal, endColor, endDepth);
            vertices[vertexCursor++] = CreateModelLineVertex(start - normal, startColor, startDepth);

            // Depth-carrying geometry is drawn with back-face culling, and Sdl3GpuDraw flips Y into NDC, so a
            // triangle faces the camera when it winds counter-clockwise in NDC -- a negative cross product
            // in this Y-down screen space. Wind every edge quad that way so none of them is culled.
            Vector2 edge1 = (end + normal) - (start + normal);
            Vector2 edge2 = (end - normal) - (start + normal);
            bool frontFacing = (edge1.X * edge2.Y) - (edge1.Y * edge2.X) < 0.0f;
            int second = frontFacing ? first + 1 : first + 2;
            int third = frontFacing ? first + 2 : first + 1;
            int fourth = frontFacing ? first + 3 : first + 2;
            int fifth = frontFacing ? first + 2 : first + 3;
            indices[indexCursor++] = first;
            indices[indexCursor++] = second;
            indices[indexCursor++] = third;
            indices[indexCursor++] = first;
            indices[indexCursor++] = fifth;
            indices[indexCursor++] = fourth;
        }

        if (indexCursor == 0)
        {
            return;
        }

        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SDL.RenderGeometry(renderer, IntPtr.Zero, vertices, vertexCursor, indices, indexCursor);
    }

    private static SDL.FColor ResolveModelLineColor(Color lineColor, float opacity, float depth, float nearestDepth, float depthSpan)
    {
        float nearness = 1.0f - Math.Clamp((depth - nearestDepth) / depthSpan, 0.0f, 1.0f);
        return ToSdlFColor(ApplyOpacity(ScaleColor(lineColor, 0.45f + (0.55f * nearness)), opacity));
    }

    // 0.02% of the camera distance: well under one world unit at the model skins' framing. It only has to
    // beat rounding for an edge lying exactly on a surface; 0.2% was several units, more than a cabinet side
    // panel's thickness, and let edges just inside the panel show through it.
    private const float ModelLineDepthBiasFraction = 0.0002f;

    private static SDL.Vertex CreateModelLineVertex(Vector2 position, SDL.FColor color, float depth)
        => new SDL.Vertex
        {
            Position = new SDL.FPoint { X = position.X, Y = position.Y },
            Color = color,
            Depth = depth,
            DepthBias = depth * ModelLineDepthBiasFraction
        };

    private static ModelMesh CreateFallbackCabinetWireframeMesh()
    {
        Vector3[] vertices =
        [
            new(-0.47f, -0.50f, -0.34f),
            new(-0.42f, -0.50f, 0.34f),
            new(-0.38f, 0.50f, 0.30f),
            new(-0.41f, 0.48f, -0.28f),
            new(-0.46f, 0.34f, -0.36f),
            new(-0.43f, 0.16f, -0.42f),
            new(-0.50f, -0.10f, -0.45f),
            new(0.47f, -0.50f, -0.34f),
            new(0.42f, -0.50f, 0.34f),
            new(0.38f, 0.50f, 0.30f),
            new(0.41f, 0.48f, -0.28f),
            new(0.46f, 0.34f, -0.36f),
            new(0.43f, 0.16f, -0.42f),
            new(0.50f, -0.10f, -0.45f),
            new(-0.32f, 0.44f, -0.395f),
            new(0.32f, 0.44f, -0.395f),
            new(0.34f, 0.35f, -0.425f),
            new(-0.34f, 0.35f, -0.425f),
            new(-0.27f, 0.20f, -0.455f),
            new(0.27f, 0.20f, -0.455f),
            new(0.25f, -0.03f, -0.475f),
            new(-0.25f, -0.03f, -0.475f),
            new(-0.38f, -0.13f, -0.455f),
            new(0.38f, -0.13f, -0.455f),
            new(0.36f, -0.23f, -0.430f),
            new(-0.36f, -0.23f, -0.430f),
            new(-0.16f, -0.30f, -0.405f),
            new(0.16f, -0.30f, -0.405f),
            new(0.14f, -0.45f, -0.365f),
            new(-0.14f, -0.45f, -0.365f),
            new(-0.09f, -0.16f, -0.470f),
            new(-0.05f, -0.12f, -0.470f),
            new(-0.01f, -0.16f, -0.470f),
            new(-0.05f, -0.20f, -0.470f),
            new(0.10f, -0.16f, -0.470f),
            new(0.16f, -0.13f, -0.470f),
            new(0.22f, -0.16f, -0.470f),
            new(0.16f, -0.19f, -0.470f)
        ];

        ModelTriangle[] triangles =
        [
            new(0, 1, 2),
            new(0, 2, 3),
            new(0, 3, 4),
            new(0, 4, 5),
            new(0, 5, 6),
            new(0, 6, 7),
            new(7, 9, 8),
            new(7, 10, 9),
            new(7, 11, 10),
            new(7, 12, 11),
            new(7, 13, 12),
            new(1, 8, 9),
            new(1, 9, 2),
            new(2, 9, 10),
            new(2, 10, 3),
            new(3, 10, 11),
            new(3, 11, 4),
            new(4, 11, 12),
            new(4, 12, 5),
            new(5, 12, 13),
            new(5, 13, 6),
            new(6, 13, 7),
            new(0, 7, 8),
            new(0, 8, 1),
            new(14, 15, 16),
            new(14, 16, 17),
            new(18, 19, 20),
            new(18, 20, 21),
            new(22, 23, 24),
            new(22, 24, 25),
            new(26, 27, 28),
            new(26, 28, 29),
            new(30, 31, 32),
            new(30, 32, 33),
            new(34, 35, 36),
            new(34, 36, 37)
        ];

        for (int index = 0; index < vertices.Length; index++)
        {
            vertices[index] = new Vector3(vertices[index].X / 3.0f, vertices[index].Y, vertices[index].Z);
        }

        return new ModelMesh(
            vertices,
            triangles,
            Array.Empty<Vector2>(),
            Array.Empty<string>(),
            Array.Empty<string>(),
            Array.Empty<Vector3>(),
            Array.Empty<float>());
    }

    private void DrawFallbackCabinetModelShape(
        IntPtr renderer,
        UIShape shape,
        RectangleF bounds,
        Color lineColor)
    {
        if (!ModelProjection.TryProject(
                FallbackCabinetWireframeMesh,
                shape.SceneParams,
                shape.AspectConstraint,
                bounds,
                minimumCameraDistance: 900.0f,
                centerZScale: 0.25f,
                out ProjectedModelGeometry geometry))
        {
            DrawProjectedCubeShape(renderer, shape, bounds, lineColor, shape.SceneParams.Opacity, forceWireframe: true);
            return;
        }

        ProjectedModelTriangle[] sortedTriangles = (ProjectedModelTriangle[])geometry.Triangles.Clone();
        Array.Sort(sortedTriangles, CompareProjectedModelTrianglesForPaint);
        DrawModelWireframe(renderer, geometry, sortedTriangles, lineColor, shape.SceneParams.Opacity);
    }

    private void DrawModelWireframe(
        IntPtr renderer,
        ProjectedModelGeometry geometry,
        ProjectedModelTriangle[] sortedTriangles,
        Color lineColor,
        float opacity,
        int diagnosticEdgeCount = 0)
    {
        foreach (ProjectedModelTriangle triangle in sortedTriangles)
        {
            PointF a = geometry.ScreenPoints[triangle.A];
            PointF b = geometry.ScreenPoints[triangle.B];
            PointF c = geometry.ScreenPoints[triangle.C];

            SDL.FPoint[] polyline =
            [
                new SDL.FPoint { X = a.X, Y = a.Y },
                new SDL.FPoint { X = b.X, Y = b.Y },
                new SDL.FPoint { X = c.X, Y = c.Y },
                new SDL.FPoint { X = a.X, Y = a.Y }
            ];
            Color shadeColor = ScaleColor(lineColor, 0.4f + (triangle.LightAmount * 0.75f));
            DrawPolyline(renderer, polyline, shadeColor, opacity);
        }

        diagnosticEdgeCount = Math.Clamp(diagnosticEdgeCount, 0, 6);
        if (diagnosticEdgeCount == 0)
        {
            return;
        }

        Color[] diagnosticColors =
        [
            Color.FromArgb(255, 255, 0, 0),
            Color.FromArgb(255, 0, 255, 0),
            Color.FromArgb(255, 0, 0, 255),
            Color.FromArgb(255, 0, 255, 255),
            Color.FromArgb(255, 255, 0, 255),
            Color.FromArgb(255, 255, 255, 0)
        ];
        int drawnEdgeCount = 0;
        foreach (ProjectedModelTriangle triangle in geometry.Triangles.OrderBy(static triangle => triangle.SourceTriangleIndex))
        {
            PointF[] vertices =
            [
                geometry.ScreenPoints[triangle.A],
                geometry.ScreenPoints[triangle.B],
                geometry.ScreenPoints[triangle.C]
            ];
            for (int triangleEdgeIndex = 0; triangleEdgeIndex < 3; triangleEdgeIndex++)
            {
                PointF start = vertices[triangleEdgeIndex];
                PointF end = vertices[(triangleEdgeIndex + 1) % 3];
                DrawThickLine(
                    renderer,
                    start,
                    end,
                    diagnosticColors[drawnEdgeCount],
                    opacity,
                    5.0f);
                drawnEdgeCount++;
                if (drawnEdgeCount >= diagnosticEdgeCount)
                {
                    return;
                }
            }
        }
    }

    private static int CompareProjectedModelTrianglesForPaint(ProjectedModelTriangle left, ProjectedModelTriangle right)
    {
        int depthComparison = CompareDepthForPaint(left.AverageDepth, right.AverageDepth);
        return depthComparison != 0
            ? depthComparison
            : left.SourceTriangleIndex.CompareTo(right.SourceTriangleIndex);
    }

    // TODO(revert candidate): this rewrite (and ResolveModelRenderTrianglePaintDepth /
    // ResolveModelTriangleDepthBias below) was an attempt to fix the dark-side-art bug via the shared
    // renderer's paint-order/depth-bias logic. Ruled out as the real cause: .w3d and .3ds share this exact
    // same downstream renderer and render the same cabinets correctly, so a shared-renderer bug can't
    // explain a failure that's specific to .obj-loaded models. Did not fix the target bug when tested --
    // kept in place only because it did not regress
    // any previously-working case either (Omega Race, Zoo Keeper, Aliens all re-verified after this
    // change). Revert to the original fixed-tolerance pairwise comparator once the real (.obj-specific)
    // cause is found and fixed, unless this turns out to be an independent, separately-worth-keeping
    // improvement.
    private static int CompareModelRenderTrianglesForPaint(ModelRenderTriangle left, ModelRenderTriangle right)
    {
        // Previously this combined several independent pairwise rules (translucency beats opaque, higher
        // paint priority beats lower, textured beats untextured -- each only within a fixed absolute
        // depth-overlap window: 96 units for translucency, 8+12 for the other two). Two problems: (1) a
        // comparator built from several such conditional overrides isn't guaranteed to be a consistent
        // total order (A-drawn-after-B and B-drawn-after-C doesn't guarantee A-drawn-after-C), which
        // List.Sort's introspective sort can resolve inconsistently -- more likely to actually surface as
        // triangle count grows, matching this bug affecting only the highest-poly models in the corpus;
        // (2) the fixed absolute tolerances stopped engaging once a real depth gap (e.g. between a
        // Max2Obj-synthesized Extrude side wall and the cabinet body it's attached to) exceeded them,
        // letting the opaque body paint over a correctly-textured, correctly-submitted side wall every
        // time instead of never (confirmed via a w3d-vs-.obj ground-truth audit across 9 paired models, 6 of which -- all Extrude-sourced --
        // rendered their side art solid black despite the GPU draw call itself succeeding). Folding the
        // same preferences into a continuous adjustment of the sort key itself (smaller effective depth
        // paints later/on top, matching CompareDepthForPaint's convention) keeps the comparator a strict,
        // transitive ordering on a single scalar per triangle, and scales with each triangle's own depth
        // (dominated by TryProject's fixed ~900-unit camera distance) instead of a guessed fixed constant
        // -- while still being small enough that a genuinely large, real depth difference always wins.
        int depthComparison = CompareDepthForPaint(ResolveModelRenderTrianglePaintDepth(left), ResolveModelRenderTrianglePaintDepth(right));
        return depthComparison != 0
            ? depthComparison
            : left.SourceTriangleIndex.CompareTo(right.SourceTriangleIndex);
    }

    private static float ResolveModelRenderTrianglePaintDepth(ModelRenderTriangle triangle)
    {
        float referenceDepth = Math.Max(1.0f, Math.Abs(triangle.AverageDepth));
        float adjusted = triangle.AverageDepth;
        if (triangle.Texture is not null)
        {
            adjusted -= referenceDepth * 0.02f;
        }

        if (triangle.PaintPriority > 0)
        {
            adjusted -= referenceDepth * 0.0017f * triangle.PaintPriority;
        }

        if (IsModelRenderTriangleTranslucent(triangle))
        {
            adjusted -= referenceDepth * 0.25f;
        }

        return adjusted;
    }

    // Was a strict < 0.999f/< 255 check -- same class of false-positive already fixed twice elsewhere in
    // this file for the identical reason (see UploadTexture's own opacity scan and the second one near
    // line 1113, both moved to a <250/255 tolerance after confirming compression/rounding noise routinely
    // leaves near-opaque materials a hair under 255/1.0, not genuine translucency). This one was missed --
    // confirmed via a corpus-wide scan of every .mtl's `d` value: 614 of ~700 materials read exactly 0.995
    // (an artist's Material Editor "just barely nonzero" transparency default, faithfully decoded by
    // Max2Obj -- NOT a converter bug, the real file value genuinely is 0.995), clustered with a handful of
    // other 0.99-0.999 values from the same source -- vs. only 3 genuinely, intentionally translucent
    // materials corpuswide, at 0.9, 0.25, and 0.05, well clear of that cluster. The strict threshold
    // classified nearly every material in the corpus as "translucent," triggering the -0.25*referenceDepth
    // paint-depth adjustment meant for real see-through surfaces (see ResolveModelRenderTrianglePaintDepth)
    // on ordinary opaque geometry -- confirmed as the cause of Centipede's speckled noise artifact at the
    // seam between its "top" piece (d=0.99) and side-art panel (d=0.9941176): two adjacent, both-opaque
    // surfaces getting inconsistent multi-hundred-unit depth shifts. Ground-truthed the geometry itself is
    // correct first (a 3ds Max render of the same seam shows no artifact at all) before concluding this was
    // a renderer classification bug, not a converter one.
    private static bool IsModelRenderTriangleTranslucent(ModelRenderTriangle triangle)
    {
        return triangle.Texture is not null
            ? triangle.TextureHasAlpha || triangle.TextureVertexColor.A < 0.98f
            : triangle.FillColor.A < 250;
    }

    private static int CompareDepthForPaint(float leftDepth, float rightDepth)
    {
        int leftBucket = QuantizePaintDepth(leftDepth);
        int rightBucket = QuantizePaintDepth(rightDepth);
        return rightBucket.CompareTo(leftBucket);
    }

    private static int QuantizePaintDepth(float depth)
    {
        if (!float.IsFinite(depth))
        {
            return int.MinValue;
        }

        // Bucket resolution: fine enough to tell apart a decal glued a fraction of a unit in front of
        // its own host surface (confirmed via 3ds Max ground truth on Spy Hunter's side art: the separate
        // decal quad sits only ~0.03 units in front of the wall's own textured cap face) from real
        // floating-point noise (~1e-4 units at this coordinate scale) -- so a genuine small gap no longer
        // collapses into a tie that falls through to the essentially-arbitrary SourceTriangleIndex
        // tie-break below. Previously 4.0f (0.25-unit buckets), which swallowed gaps this small.
        return (int)Math.Clamp(MathF.Round(depth * 64.0f), int.MinValue, int.MaxValue);
    }

    private static readonly HashSet<string> _loggedRenderTriangleMaterials = new(StringComparer.Ordinal);

    private static List<ModelRenderTriangle> BuildModelRenderTriangles(
        ModelMesh mesh,
        ProjectedModelGeometry geometry,
        Color fallbackFillColor,
        float opacity,
        ModelMaterialRenderData[] resolvedMaterials,
        Action<string>? debugLog = null)
    {
        bool timingTrace = Environment.GetEnvironmentVariable("KHDEBUG_BUILD_TIMING_TRACE") == "1";
        // CPU perspective-correction subdivision is OFF by default. It was a workaround from before the
        // GPU path carried W, and it is now redundant: Sdl3GpuDraw.Record sets perspectiveW = vertex.Depth
        // and emits (ndcX*w, ndcY*w, depth*w, w), so after the perspective divide the screen position is
        // exact AND the hardware interpolates UVs perspective-correctly by itself.
        //
        // Leaving it on was expensive and actively harmful:
        //   - Each source triangle expanded to subdivision^2 render triangles. Measured per frame:
        //     720   732 tris ->  7,521 emitted (10.3x);  dkong 2,650 tris -> 73,175 emitted (27.6x).
        //     dkong ran at 9.3 fps; with this off it runs at 34.4 fps -- 3.69x, and 720 gained 72%.
        //   - It destabilised depth. ModelDepthProjection.Project() is non-linear and was applied PER
        //     SUB-VERTEX, so a surface's depth profile depended on how finely it happened to be split, and
        //     two neighbours split differently disagreed about the depth of the same physical surface.
        //     That is the side-art flicker: with this off, 720 went from pronounced flicker to very
        //     slight, and dkong and Track & Field to none.
        //
        // Verified against the two models the subdivision was originally written to fix: Defender's side
        // -art text renders straight without it, and Track & Field's art is clean. Five models checked
        // (720, defender, trackfld, dkong, aliens), no regressions.
        //
        // Aliens' side-art flicker is NOT this -- it is unchanged with subdivision off, and is a genuine
        // near-coincident depth tie (aliens-artleft sits 0.04 units proud of aliens-sideleft). Tracked
        // separately.
        //
        // KHDEBUG_ENABLE_SUBDIV=1 restores the old behaviour for comparison.
        bool subdivisionDisabled = Environment.GetEnvironmentVariable("KHDEBUG_ENABLE_SUBDIV") != "1";
        long tResolve = 0, tColor = 0, tSubdiv = 0, tAdd = 0, tStamp;
        List<ModelRenderTriangle> renderTriangles = new List<ModelRenderTriangle>(geometry.Triangles.Length);

        // Two adjacent triangles that share a screen-space edge (e.g. the two halves of a textured quad,
        // split along its diagonal) each pick their own subdivision level in the loop below purely from
        // their OWN area/elongation/depth-range -- but those metrics differ per triangle even for two
        // triangles sharing an edge, since each triangle's "third" vertex is different. When a foreshortened
        // decal quad is viewed near edge-on, its two triangles routinely disagree on how many times to
        // split (confirmed via KHDEBUG_TRACE_SUBDIV on Arkanoid's side-art decal, a single 2-triangle Plane:
        // the two triangles' independently-computed subdivision counts diverge specifically at grazing
        // angles). Each triangle then tessellates its own edge into a different number of points, so the
        // shared diagonal edge's points don't line up between the two -- a classic T-junction crack that
        // exposes whatever is behind the model (the background) through the gap. This matches a screen
        // recording showing a dark wedge opening/closing along that exact diagonal as the camera rotates,
        // and is the same underlying class as the previously-documented Tapper corner-gap "renderer
        // T-junction" suspicion. Fix: precompute each edge's required subdivision ONCE, keyed by its two
        // (shared, since ScreenPoints/WorldPoints are indexed per source vertex, not per triangle-corner)
        // vertex indices, taking the max of every triangle that touches it -- then every triangle uses, for
        // each of its three edges, at least that shared maximum. Two sibling triangles therefore always
        // agree on the point count along their shared edge, eliminating the crack. This is a pure
        // upper-bound (max-only) adjustment: no triangle's subdivision level ever needs to be computed
        // differently, only raised to match a busier neighbor, so it cannot make a previously-correct
        // (non-cracking) tessellation worse.
        Dictionary<long, int> edgeMaxSubdivision = new Dictionary<long, int>(geometry.Triangles.Length * 2);
        foreach (ProjectedModelTriangle edgeScanTriangle in geometry.Triangles)
        {
            int raw = ResolveModelTextureSubdivision(
                geometry.ScreenPoints[edgeScanTriangle.A],
                geometry.ScreenPoints[edgeScanTriangle.B],
                geometry.ScreenPoints[edgeScanTriangle.C],
                geometry.WorldPoints[edgeScanTriangle.A].Z,
                geometry.WorldPoints[edgeScanTriangle.B].Z,
                geometry.WorldPoints[edgeScanTriangle.C].Z);
            if (raw <= 1)
            {
                continue;
            }

            UpdateEdgeMaxSubdivision(edgeMaxSubdivision, edgeScanTriangle.A, edgeScanTriangle.B, raw);
            UpdateEdgeMaxSubdivision(edgeMaxSubdivision, edgeScanTriangle.B, edgeScanTriangle.C, raw);
            UpdateEdgeMaxSubdivision(edgeMaxSubdivision, edgeScanTriangle.C, edgeScanTriangle.A, raw);
        }

        foreach (ProjectedModelTriangle projectedTriangle in geometry.Triangles)
        {
            tStamp = timingTrace ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            PointF a = geometry.ScreenPoints[projectedTriangle.A];
            PointF b = geometry.ScreenPoints[projectedTriangle.B];
            PointF c = geometry.ScreenPoints[projectedTriangle.C];
            float depthA = geometry.WorldPoints[projectedTriangle.A].Z;
            float depthB = geometry.WorldPoints[projectedTriangle.B].Z;
            float depthC = geometry.WorldPoints[projectedTriangle.C].Z;
            int triangleEdgeMaxSubdivision = subdivisionDisabled ? 1 : Math.Max(
                GetEdgeMaxSubdivision(edgeMaxSubdivision, projectedTriangle.A, projectedTriangle.B),
                Math.Max(
                    GetEdgeMaxSubdivision(edgeMaxSubdivision, projectedTriangle.B, projectedTriangle.C),
                    GetEdgeMaxSubdivision(edgeMaxSubdivision, projectedTriangle.C, projectedTriangle.A)));

            Color materialColor = Color.Empty;
            float materialOpacity = 1.0f;
            int materialPaintPriority = 0;
            bool materialTextureIsOpaque = false;
            bool materialTextureHasAlpha = false;
            Color materialTextureFallbackColor = Color.Transparent;
            TextureEntry? textureEntry = null;
            Vector2 uvA = Vector2.Zero;
            Vector2 uvB = Vector2.Zero;
            Vector2 uvC = Vector2.Zero;
            bool hasTexture = false;
            if (projectedTriangle.SourceTriangleIndex >= 0 &&
                projectedTriangle.SourceTriangleIndex < mesh.Triangles.Length)
            {
                ModelTriangle sourceTriangle = mesh.Triangles[projectedTriangle.SourceTriangleIndex];
                if (sourceTriangle.MaterialIndex >= 0 &&
                    sourceTriangle.MaterialIndex < resolvedMaterials.Length)
                {
                    ModelMaterialRenderData material = resolvedMaterials[sourceTriangle.MaterialIndex];
                    materialColor = material.DiffuseColor;
                    materialOpacity = material.Opacity;
                    materialPaintPriority = material.PaintPriority;
                    materialTextureIsOpaque = material.TextureIsOpaque;
                    materialTextureHasAlpha = material.TextureHasAlpha;
                    materialTextureFallbackColor = material.TextureFallbackColor;
                    if (material.Texture is not null &&
                        sourceTriangle.UVA >= 0 &&
                        sourceTriangle.UVB >= 0 &&
                        sourceTriangle.UVC >= 0 &&
                        sourceTriangle.UVA < mesh.TextureCoordinates.Length &&
                        sourceTriangle.UVB < mesh.TextureCoordinates.Length &&
                        sourceTriangle.UVC < mesh.TextureCoordinates.Length)
                    {
                        textureEntry = material.Texture;
                        uvA = TransformModelTextureCoordinate(mesh.TextureCoordinates[sourceTriangle.UVA], material);
                        uvB = TransformModelTextureCoordinate(mesh.TextureCoordinates[sourceTriangle.UVB], material);
                        uvC = TransformModelTextureCoordinate(mesh.TextureCoordinates[sourceTriangle.UVC], material);
                        hasTexture = true;
                    }

                    if (debugLog is not null && _loggedRenderTriangleMaterials.Add(material.Name + "|" + hasTexture))
                    {
                        debugLog($"BuildModelRenderTriangles material '{material.Name}': hasTexture={hasTexture} texturePresent={material.Texture is not null} uv=({sourceTriangle.UVA},{sourceTriangle.UVB},{sourceTriangle.UVC}) uvCoordCount={mesh.TextureCoordinates.Length}.");
                    }
                }
            }

            if (timingTrace)
            {
                tResolve += System.Diagnostics.Stopwatch.GetTimestamp() - tStamp;
                tStamp = System.Diagnostics.Stopwatch.GetTimestamp();
            }
            if (hasTexture && textureEntry is not null)
            {
                float textureLight = Math.Clamp(0.62f + (projectedTriangle.LightAmount * 0.38f), 0.35f, 1.0f);
                byte textureIntensity = (byte)Math.Clamp(
                    (int)Math.Round(textureLight * 255.0f, MidpointRounding.AwayFromZero),
                    0,
                    255);
                byte textureAlpha = (byte)Math.Clamp(
                    (int)Math.Round(materialOpacity * 255.0f, MidpointRounding.AwayFromZero),
                    0,
                    255);
                Color texturedShade = Color.FromArgb(textureAlpha, textureIntensity, textureIntensity, textureIntensity);
                SDL.FColor shadedVertexColor = ToSdlFColor(ApplyOpacity(texturedShade, opacity));
                Color textureFallbackFill = Color.Transparent;
                if (materialTextureIsOpaque)
                {
                    Color textureBaseColor = materialTextureFallbackColor.A == 0
                        ? materialColor.A == 0 ? fallbackFillColor : materialColor
                        : materialTextureFallbackColor;
                    textureFallbackFill = ScaleColor(textureBaseColor, textureLight);
                    if (materialOpacity < 1.0f)
                    {
                        textureFallbackFill = Color.FromArgb(
                            Math.Clamp((int)Math.Round(textureFallbackFill.A * materialOpacity, MidpointRounding.AwayFromZero), 0, 255),
                            textureFallbackFill.R,
                            textureFallbackFill.G,
                            textureFallbackFill.B);
                    }
                }

                int textureSubdivision = subdivisionDisabled ? 1 : Math.Max(
                    ResolveModelTextureSubdivision(a, b, c, depthA, depthB, depthC),
                    triangleEdgeMaxSubdivision);
                // The overwhelmingly common case (subdivision <= 1, i.e. this triangle's own screen size
                // didn't need splitting -- true for the vast majority of triangles in a "Model Showcase"
                // rotation at a fixed camera distance) doesn't need AddSubdividedModelRenderTriangles's
                // subdivision-loop machinery at all. Calling AddModelRenderTriangle directly for it skips
                // an entire extra function-call layer (12+ value-type parameters, several spilling to the
                // stack) that showed up as real, measurable per-triangle cost (KHDEBUG_BUILD_TIMING_TRACE)
                // on a 60,000-triangle model -- the subdivision loop itself is still used, unmodified, for
                // the rare triangle that genuinely needs splitting.
                if (textureSubdivision <= 1)
                {
                    AddModelRenderTriangle(
                        renderTriangles,
                        textureEntry,
                        materialTextureHasAlpha,
                        new ModelSubdividedVertex(a, uvA, depthA),
                        new ModelSubdividedVertex(b, uvB, depthB),
                        new ModelSubdividedVertex(c, uvC, depthC),
                        shadedVertexColor,
                        textureFallbackFill,
                        materialPaintPriority,
                        projectedTriangle.SourceTriangleIndex);
                }
                else
                {
                    AddSubdividedModelRenderTriangles(
                        renderTriangles,
                        textureEntry,
                        materialTextureHasAlpha,
                        a,
                        b,
                        c,
                        uvA,
                        uvB,
                        uvC,
                        depthA,
                        depthB,
                        depthC,
                        shadedVertexColor,
                        textureFallbackFill,
                        materialPaintPriority,
                        textureSubdivision,
                        perspectiveCorrectUv: true,
                        projectedTriangle.SourceTriangleIndex);
                }
                if (timingTrace)
                {
                    tAdd += System.Diagnostics.Stopwatch.GetTimestamp() - tStamp;
                }

                continue;
            }

            Color triangleBaseColor = materialColor.A == 0 ? fallbackFillColor : materialColor;
            float untexturedLight = Math.Clamp(0.24f + (projectedTriangle.LightAmount * 0.76f), 0.15f, 1.0f);
            Color shadedFill = ScaleColor(triangleBaseColor, untexturedLight);
            if (materialOpacity < 1.0f)
            {
                shadedFill = Color.FromArgb(
                    Math.Clamp((int)Math.Round(shadedFill.A * materialOpacity, MidpointRounding.AwayFromZero), 0, 255),
                    shadedFill.R,
                    shadedFill.G,
                    shadedFill.B);
            }
            if (timingTrace)
            {
                tColor += System.Diagnostics.Stopwatch.GetTimestamp() - tStamp;
                tStamp = System.Diagnostics.Stopwatch.GetTimestamp();
            }
            int geometrySubdivision = subdivisionDisabled ? 1 : Math.Min(
                Math.Max(ResolveModelTextureSubdivision(a, b, c, depthA, depthB, depthC), triangleEdgeMaxSubdivision),
                ModelGeometryMaxSubdivision);
            if (timingTrace)
            {
                tSubdiv += System.Diagnostics.Stopwatch.GetTimestamp() - tStamp;
                tStamp = System.Diagnostics.Stopwatch.GetTimestamp();
            }
            // Same direct-call shortcut as the textured branch above, for the same reason -- this is the
            // path that matters most in practice, since most of a high-poly model's triangles are
            // untextured (see the batching comment in TryDrawModelShape: ~99% on Phoenix).
            if (geometrySubdivision <= 1)
            {
                AddModelRenderTriangle(
                    renderTriangles,
                    null,
                    false,
                    new ModelSubdividedVertex(a, Vector2.Zero, depthA),
                    new ModelSubdividedVertex(b, Vector2.Zero, depthB),
                    new ModelSubdividedVertex(c, Vector2.Zero, depthC),
                    default,
                    shadedFill,
                    materialPaintPriority,
                    projectedTriangle.SourceTriangleIndex);
            }
            else
            {
                AddSubdividedModelRenderTriangles(
                    renderTriangles,
                    null,
                    false,
                    a,
                    b,
                    c,
                    Vector2.Zero,
                    Vector2.Zero,
                    Vector2.Zero,
                    depthA,
                    depthB,
                    depthC,
                    default,
                    shadedFill,
                    materialPaintPriority,
                    geometrySubdivision,
                    perspectiveCorrectUv: false,
                    projectedTriangle.SourceTriangleIndex);
            }
            if (timingTrace)
            {
                tAdd += System.Diagnostics.Stopwatch.GetTimestamp() - tStamp;
            }
        }
        if (timingTrace)
        {
            double freq = System.Diagnostics.Stopwatch.Frequency;
            string line = $"TRACE buildtiming: resolve={tResolve / freq * 1000:0.0}ms color={tColor / freq * 1000:0.0}ms subdiv={tSubdiv / freq * 1000:0.0}ms add={tAdd / freq * 1000:0.0}ms triangles={geometry.Triangles.Length} emitted={renderTriangles.Count}";
            // KHDemo is a WinExe with no console, so Console.Error is discarded there, and the caller only
            // supplies debugLog when DebugModels is configured. Appending to a file keeps this measurable
            // without depending on either.
            if (debugLog is not null)
            {
                debugLog(line);
            }
            else
            {
                Console.Error.WriteLine(line);
            }

            try
            {
                System.IO.File.AppendAllText("khdemo.timing.log", line + System.Environment.NewLine);
            }
            catch (System.IO.IOException) { }
            catch (System.UnauthorizedAccessException) { }
        }

        return renderTriangles;
    }

    private static void AddSubdividedModelRenderTriangles(
        List<ModelRenderTriangle> renderTriangles,
        TextureEntry? texture,
        bool textureHasAlpha,
        PointF a,
        PointF b,
        PointF c,
        Vector2 uvA,
        Vector2 uvB,
        Vector2 uvC,
        float depthA,
        float depthB,
        float depthC,
        SDL.FColor textureVertexColor,
        Color fillColor,
        int paintPriority,
        int subdivision,
        bool perspectiveCorrectUv,
        int sourceTriangleIndex)
    {
        subdivision = Math.Max(1, subdivision);
        if (subdivision <= 1)
        {
            AddModelRenderTriangle(
                renderTriangles,
                texture,
                textureHasAlpha,
                new ModelSubdividedVertex(a, uvA, depthA),
                new ModelSubdividedVertex(b, uvB, depthB),
                new ModelSubdividedVertex(c, uvC, depthC),
                textureVertexColor,
                fillColor,
                paintPriority,
                sourceTriangleIndex);
            return;
        }

        int vertexCount = ((subdivision + 1) * (subdivision + 2)) / 2;
        ModelSubdividedVertex[] vertices = new ModelSubdividedVertex[vertexCount];
        int[] vertexIndexByGrid = new int[(subdivision + 1) * (subdivision + 1)];
        Array.Fill(vertexIndexByGrid, -1);

        int vertexIndex = 0;
        for (int i = 0; i <= subdivision; i++)
        {
            for (int j = 0; j <= subdivision - i; j++)
            {
                float weightB = i / (float)subdivision;
                float weightC = j / (float)subdivision;
                float weightA = 1.0f - weightB - weightC;
                PointF position = InterpolatePoint(a, b, c, weightA, weightB, weightC);
                Vector2 texCoord = perspectiveCorrectUv
                    ? InterpolatePerspectiveCorrectUv(
                        uvA,
                        uvB,
                        uvC,
                        depthA,
                        depthB,
                        depthC,
                        weightA,
                        weightB,
                        weightC)
                    : Vector2.Zero;
                // These are screen-space weights. Camera distance is the reciprocal
                // of interpolated reciprocal distance, just like the UV denominator.
                float depth = Khameleon.Backend.Sdl.ModelDepthProjection.Interpolate(
                    depthA, depthB, depthC, weightA, weightB, weightC);

                vertices[vertexIndex] = new ModelSubdividedVertex(position, texCoord, depth);
                vertexIndexByGrid[GetSubdividedTriangleGridIndex(i, j, subdivision)] = vertexIndex;
                vertexIndex++;
            }
        }

        for (int i = 0; i < subdivision; i++)
        {
            for (int j = 0; j < subdivision - i; j++)
            {
                ModelSubdividedVertex v0 = vertices[vertexIndexByGrid[GetSubdividedTriangleGridIndex(i, j, subdivision)]];
                ModelSubdividedVertex v1 = vertices[vertexIndexByGrid[GetSubdividedTriangleGridIndex(i + 1, j, subdivision)]];
                ModelSubdividedVertex v2 = vertices[vertexIndexByGrid[GetSubdividedTriangleGridIndex(i, j + 1, subdivision)]];
                AddModelRenderTriangle(renderTriangles, texture, textureHasAlpha, v0, v1, v2, textureVertexColor, fillColor, paintPriority, sourceTriangleIndex);

                if (j < subdivision - i - 1)
                {
                    ModelSubdividedVertex v3 = vertices[vertexIndexByGrid[GetSubdividedTriangleGridIndex(i + 1, j + 1, subdivision)]];
                    AddModelRenderTriangle(renderTriangles, texture, textureHasAlpha, v1, v3, v2, textureVertexColor, fillColor, paintPriority, sourceTriangleIndex);
                }
            }
        }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static void AddModelRenderTriangle(
        List<ModelRenderTriangle> renderTriangles,
        TextureEntry? texture,
        bool textureHasAlpha,
        ModelSubdividedVertex a,
        ModelSubdividedVertex b,
        ModelSubdividedVertex c,
        SDL.FColor textureVertexColor,
        Color fillColor,
        int paintPriority,
        int sourceTriangleIndex)
    {
        renderTriangles.Add(new ModelRenderTriangle(
            a.Position,
            b.Position,
            c.Position,
            a.Uv,
            b.Uv,
            c.Uv,
            a.Depth,
            b.Depth,
            c.Depth,
            (a.Depth + b.Depth + c.Depth) / 3.0f,
            Math.Min(a.Depth, Math.Min(b.Depth, c.Depth)),
            Math.Max(a.Depth, Math.Max(b.Depth, c.Depth)),
            texture,
            textureHasAlpha,
            textureVertexColor,
            fillColor,
            paintPriority,
            sourceTriangleIndex));
    }

    private static int _debugTextureDrawLogCount;

    private static bool DrawModelRenderTriangle(IntPtr renderer, ModelRenderTriangle triangle, float opacity, HashSet<int>? decalBiasedTriangles = null)
    {
        float depthBias = ResolveModelTriangleDepthBias(triangle, decalBiasedTriangles);
        if (triangle.Texture is not null)
        {
            if (triangle.FillColor.A != 0)
            {
                DrawGpuModelTriangle(renderer, triangle, triangle.FillColor, opacity);
            }

            SDL.SetTextureScaleMode(
                triangle.Texture.Texture,
                triangle.Texture.PreferNearestScale ? SDL.ScaleMode.Nearest : SDL.ScaleMode.Linear);
            SDL.Vertex[] vertices =
            [
                CreateModelTextureVertex(triangle.A, triangle.UvA, triangle.TextureVertexColor, triangle.DepthA, depthBias),
                CreateModelTextureVertex(triangle.B, triangle.UvB, triangle.TextureVertexColor, triangle.DepthB, depthBias),
                CreateModelTextureVertex(triangle.C, triangle.UvC, triangle.TextureVertexColor, triangle.DepthC, depthBias)
            ];

            int[] indices = [0, 1, 2];
            bool geometryResult = SDL.RenderGeometry(renderer, triangle.Texture.Texture, vertices, vertices.Length, indices, indices.Length);
            if (Environment.GetEnvironmentVariable("KHDEBUG_TEXTURE_DRAW") == "1" &&
                System.Threading.Interlocked.Increment(ref _debugTextureDrawLogCount) <= 40)
            {
                Console.Error.WriteLine($"TRACE DrawModelRenderTriangle: textureHandle={triangle.Texture.Texture} fillColor={triangle.FillColor} uvA={triangle.UvA} uvB={triangle.UvB} uvC={triangle.UvC} geometryResult={geometryResult}");
            }
            return geometryResult;
        }

        return DrawGpuModelTriangle(renderer, triangle, triangle.FillColor, opacity);
    }

    // Batched counterpart of DrawModelRenderTriangle's textured-triangle branch, for a group of triangles
    // already known (by the caller) to share one texture, need no extra FillColor fallback layer, and
    // carry no real texture alpha -- see TryDrawModelShape's opaqueBatchesByTexture grouping for why that
    // makes draw order irrelevant here. Builds one combined vertex/index buffer instead of a fresh 3-vertex
    // array per triangle and issues a single SDL.RenderGeometry call for the whole group -- this is the
    // actual fix for high-poly models rendering at 1-2fps: the per-triangle path meant one GPU pipeline
    // bind, one sampler bind, and one indexed draw call per triangle in Sdl3GpuDraw.Present (60,400 of each
    // for Phoenix), on top of the per-triangle heap allocations RenderGeometry's own array copies added.
    private static bool DrawModelRenderTriangleBatch(IntPtr renderer, List<ModelRenderTriangle> triangles, HashSet<int>? decalBiasedTriangles = null)
    {
        if (triangles.Count == 0)
        {
            return true;
        }

        IntPtr textureHandle = triangles[0].Texture!.Texture;
        SDL.SetTextureScaleMode(
            textureHandle,
            triangles[0].Texture!.PreferNearestScale ? SDL.ScaleMode.Nearest : SDL.ScaleMode.Linear);
        SDL.Vertex[] vertices = new SDL.Vertex[triangles.Count * 3];
        int[] indices = new int[triangles.Count * 3];
        for (int i = 0; i < triangles.Count; i++)
        {
            ModelRenderTriangle triangle = triangles[i];
            float depthBias = ResolveModelTriangleDepthBias(triangle, decalBiasedTriangles);
            int baseIndex = i * 3;
            vertices[baseIndex] = CreateModelTextureVertex(triangle.A, triangle.UvA, triangle.TextureVertexColor, triangle.DepthA, depthBias);
            vertices[baseIndex + 1] = CreateModelTextureVertex(triangle.B, triangle.UvB, triangle.TextureVertexColor, triangle.DepthB, depthBias);
            vertices[baseIndex + 2] = CreateModelTextureVertex(triangle.C, triangle.UvC, triangle.TextureVertexColor, triangle.DepthC, depthBias);
            indices[baseIndex] = baseIndex;
            indices[baseIndex + 1] = baseIndex + 1;
            indices[baseIndex + 2] = baseIndex + 2;
        }
        return SDL.RenderGeometry(renderer, textureHandle, vertices, vertices.Length, indices, indices.Length);
    }

    // Batched counterpart of DrawGpuModelTriangle for a group of fully-opaque, untextured (flat-shaded)
    // triangles -- see TryDrawModelShape's opaqueFlatBatch grouping. Per-vertex color already varies
    // triangle to triangle (each vertex carries its own shaded fill color), so unlike the textured batch
    // above there's no texture/sampler state to group by at all -- every triangle in this category can go
    // into one shared buffer regardless of its individual color. This is the batch that matters most in
    // practice: most of a high-poly model's triangles turn out to be flat-shaded, not textured (~99% on
    // Phoenix), so this is what actually collapses tens of thousands of draw calls down to one.
    private static bool DrawModelRenderTriangleFlatBatch(IntPtr renderer, List<ModelRenderTriangle> triangles, float opacity = 1.0f)
    {
        if (triangles.Count == 0)
        {
            return true;
        }

        SDL.Vertex[] vertices = new SDL.Vertex[triangles.Count * 3];
        int[] indices = new int[triangles.Count * 3];
        for (int i = 0; i < triangles.Count; i++)
        {
            ModelRenderTriangle triangle = triangles[i];
            // The original opaque-only call site never needed this (global opacity is always ~1 there,
            // see opaqueGlobalOpacity in TryDrawModelShape) -- the ordered/translucent run-length-batched
            // call site does, since it can be reached with real partial shape opacity, and (unlike the
            // textured path, whose TextureVertexColor already has opacity baked in at build time) flat
            // FillColor does not; DrawGpuModelTriangle's per-triangle path always applied it here.
            SDL.FColor vertexColor = ToSdlFColor(opacity >= 0.999f ? triangle.FillColor : ApplyOpacity(triangle.FillColor, opacity));
            float depthBias = ResolveModelTriangleDepthBias(triangle);
            int baseIndex = i * 3;
            vertices[baseIndex] = CreateModelTextureVertex(triangle.A, Vector2.Zero, vertexColor, triangle.DepthA, depthBias);
            vertices[baseIndex + 1] = CreateModelTextureVertex(triangle.B, Vector2.Zero, vertexColor, triangle.DepthB, depthBias);
            vertices[baseIndex + 2] = CreateModelTextureVertex(triangle.C, Vector2.Zero, vertexColor, triangle.DepthC, depthBias);
            indices[baseIndex] = baseIndex;
            indices[baseIndex + 1] = baseIndex + 1;
            indices[baseIndex + 2] = baseIndex + 2;
        }
        return SDL.RenderGeometry(renderer, IntPtr.Zero, vertices, vertices.Length, indices, indices.Length);
    }

    private static bool DrawGpuModelTriangle(IntPtr renderer, ModelRenderTriangle triangle, Color color, float opacity)
    {
        SDL.FColor vertexColor = ToSdlFColor(ApplyOpacity(color, opacity));
        float depthBias = ResolveModelTriangleDepthBias(triangle);
        SDL.Vertex[] vertices =
        [
            CreateModelTextureVertex(triangle.A, Vector2.Zero, vertexColor, triangle.DepthA, depthBias),
            CreateModelTextureVertex(triangle.B, Vector2.Zero, vertexColor, triangle.DepthB, depthBias),
            CreateModelTextureVertex(triangle.C, Vector2.Zero, vertexColor, triangle.DepthC, depthBias)
        ];
        int[] indices = [0, 1, 2];
        return SDL.RenderGeometry(renderer, IntPtr.Zero, vertices, vertices.Length, indices, indices.Length);
    }

    // REVERTED: this unconditional per-textured-triangle GPU depth bias (previously ~2% of AverageDepth,
    // ~18-20 units at this renderer's fixed ~900-unit camera distance) was an attempt to fix the
    // dark-side-art bug and, per the comment this
    // replaced, never actually fixed it -- kept in place only because it hadn't been observed to regress
    // anything at the time. It does regress real geometry: Mr. Do's mrdo-backplate (a textured decal
    // legitimately positioned ~6-8 units farther from the camera than the opaque mrdo-back panel in front
    // of it) had that real gap overridden by the ~18-20 unit bias, making the decal test as CLOSER than
    // the panel and paint through it -- confirmed via 3ds Max ground truth that the source geometry/
    // materials are correct and the panel renders solid black head-on, so the bleed-through was renderer-
    // only. Unlike the CPU paint-order-only case just above, this path feeds the real per-pixel GPU depth
    // test (Sdl3GpuDraw.cs: `rasterDepth = vertex.Depth - depthBias`), so biasing it doesn't just reorder a
    // painter's-algorithm tie-break -- it corrupts the actual depth comparison for ANY textured triangle,
    // not just ones genuinely coincident with something behind them. PaintPriority is left in the
    // signature for now (harmless -- it's hard-coded to 0 at every call site) and still doesn't
    // contribute. If dark-side-art needs a fix, ResolveModelRenderTrianglePaintDepth's own textured-bias
    // term (same flaw, CPU paint-order path only) is the next place to look -- not this one.
    //
    // A SEPARATE, much smaller regression turned up after the revert above: Aliens' aliens-artleft/
    // -artright side-art decals (flat Planes, mounted directly against the aliens-sideleft/-sideright body
    // panels) went dark/patchy during rotation. Ground-truthed via 3ds Max that this is NOT a converter bug
    // -- the decal's world position exactly matches meshop.getMapVert-adjacent world-space data (a real,
    // deliberate ~0.042-unit gap the artist modeled, correctly preserved end to end) -- so with zero bias
    // this really is a genuine GPU depth-buffer *precision* limit: the depth target is D16Unorm
    // (Sdl3GpuDeviceContext.DepthFormat), and at this renderer's fixed ~900-unit camera distance the
    // normalized-to-raw scaling in Sdl3GpuDraw.cs (`rasterDepth / 10000f`) means one quantization step is
    // roughly 0.15 raw units -- comfortably larger than a real 0.042-unit gap, so the true, unbiased depth
    // test can't reliably resolve it (a coin flip depending on rounding, hence "patchy during rotation"
    // rather than "always wrong"). This is the standard decal-vs-host-surface z-fighting problem real-time
    // renderers normally solve with a small, fixed polygon-offset-style bias -- NOT the same mechanism as
    // the removed one above: fixed magnitude (not scaled by AverageDepth/the ~900-unit camera distance), so
    // it can't grow into the 18-20 unit bias that broke Mr. Do. 0.3 units clears one depth-quantization
    // step with margin, while staying ~20x smaller than Mr. Do's real 6-8 unit gap and ~25x smaller than
    // dark-side-art's still-open, much larger gaps -- so it can't flip either of those. (0.3 was also this
    // renderer's own original fixed bias before a later pass widened it into the now-removed
    // AverageDepth-scaled version specifically because 0.3 couldn't overcome dark-side-art's bigger gaps --
    // it was never observed to cause a regression on its own.)
    // Textured triangles get the established 0.3 decal-vs-host bias (see the comment block above). That
    // covers a textured decal mounted against an untextured (or differently-textured) host, but has no way
    // to resolve a tie between two UNTEXTURED surfaces -- which is exactly what Ms. Pac-Man's
    // rechtsmspacman (the yellow T-molding trim) and Box02-mspacman (the plain black back panel) are.
    // Ground-truthed via 3dsmaxbatch (both objects' real evaluated meshes, not a guess): rechtsmspacman's
    // real Y extent reaches 39.0869, Box02-mspacman's real max Y is 38.9738 -- a genuine ~0.11-unit gap the
    // artist modeled (not a converter/tessellation error; the .max file's OWN evaluated geometry has this
    // exact gap), close enough to fall into the same D16Unorm depth-quantization tie class as the
    // already-documented Aliens decal case above, but with neither side textured so the texture-based bias
    // can't tell them apart. A backface-culling A/B test (KHDEBUG_DISABLE_MODEL_CULLING=1) confirmed this
    // is a real render-time tie, not a converter winding bug: with culling off the back panel renders
    // cleanly opaque black (correct); with culling on, the trim wins the tie instead and shows through
    // where the solid back panel should hide it -- separately ground-truthed the trim's own winding
    // directly too (3dsmaxbatch face normals at multiple points along the real mesh), and it exactly
    // matches this converter's own output, so the trim itself isn't miswound either -- purely a depth-tie
    // resolution problem between two correctly-decoded objects.
    //
    // REVERTED: PaintPriority was briefly wired to a per-(model, material) name-lookup override
    // (ResolveModelMaterialPaintPriorityOverride, keyed on "mspacman"/"mspacman-black") to resolve a
    // depth-tie between Ms. Pac-Man's T-molding trim and its back panel. Explicit standing rule: never
    // make model-specific changes to the converter/renderer -- reverted. PaintPriority is left in the
    // signature/struct (harmless -- hard-coded to 0 at every call site) in case a future GENERAL rule for
    // untextured-vs-untextured depth ties is found; it contributes nothing right now.
    private static float ResolveModelTriangleDepthBias(ModelRenderTriangle triangle, HashSet<int>? decalBiasedTriangles = null)
    {
        float bias = triangle.Texture is not null ? 0.3f : 0.0f;
        // Extra nudge for a triangle specifically identified (see FindNearCoincidentDecalTriangles) as
        // one side of a genuinely near-coincident pair against a DIFFERENT object's triangle -- scoped to
        // this exact triangle only, unlike the two reverted whole-batch-bias attempts. 0.8f is comfortably
        // larger than every documented real coincident-pair gap in this corpus (Aliens ~0.042, Ms. Pac-Man
        // T-molding ~0.11) and comfortably smaller than Mr. Do's real, legitimate 6-8 unit gap (which
        // FindNearCoincidentDecalTriangles' own epsilon already excludes from matching at all) -- same
        // reasoning the original 0.3f textured bias used.
        if (decalBiasedTriangles is not null && decalBiasedTriangles.Contains(triangle.SourceTriangleIndex))
        {
            // 0.8 was sized when the depth buffer could not separate these surfaces at ALL: at the
            // corpus's camera distances a 0.04 or 0.097 unit gap rounded to the SAME float32 depth, so the
            // bias was the only thing deciding the order and it had to be large enough to dominate. With
            // the depth range now fitted per frame (ModelDepthProjection.SetRange) those gaps resolve to
            // hundreds or thousands of ULPs, and a 0.8-unit nudge is no longer a tie-breaker -- it is
            // eight times Golden Tee's real 0.097 gap and simply overrides the true geometry.
            //
            // That is visible: GTG's `coinsides` decal sits 0.097 proud of `gtg-cabinet`, whose texture is
            // literally black.png, and 95 of its triangles are bias-classified. Biasing the wrong side of
            // that pair puts the black cabinet in front of the decal -- the large black triangle reported
            // after the depth fix.
            //
            // The bias now only has to break GENUINE coincidence (Star Trek's bezel pair is ~0.0002 apart),
            // not out-vote real separation, so it is sized between the two: large enough to order surfaces
            // the geometry itself does not separate, far smaller than any real gap in the corpus
            // (Aliens 0.042, Golden Tee 0.097, Ms. Pac-Man T-molding 0.11).
            //
            // KHDEBUG_DECAL_BIAS=<units> overrides it; KHDEBUG_DISABLE_DECALBIAS=1 drops it entirely.
            if (Environment.GetEnvironmentVariable("KHDEBUG_DISABLE_DECALBIAS") != "1")
            {
                bias += Environment.GetEnvironmentVariable("KHDEBUG_DECAL_BIAS") is string biasText &&
                    float.TryParse(biasText, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out float biasOverride) && biasOverride >= 0f
                    ? biasOverride : 0.01f;
            }
        }
        return bias;
    }

    // Finds specific triangle PAIRS from DIFFERENT opaque texture batches that are near-coincident (their
    // screen-space footprints overlap AND their real depth values sit within a small epsilon of each
    // other) -- the structural signature of a decal/overlay object modeled flush against its own backing
    // surface (Aliens' side-art decal vs. its wall, GTG's coinsides vs. cabinet body, Arkanoid's decal vs.
    // its wall's own wood-grain faces, etc.). Unlike the two REVERTED whole-batch-bias attempts (see the
    // comment above the opaque-batch draw loop), this biases only the specific triangles found near a
    // specific rival, so it can never leak onto unrelated geometry elsewhere on the model that merely
    // shares the same texture. Bounded to a fixed total triangle-pair comparison budget so it can never
    // meaningfully hurt per-frame cost even on a model with many/large batches -- worst case, some
    // coincident pairs simply go undetected (same as before this fix existed), never worse.
    // Accumulated near-coincident decal pairs for the model currently being drawn. Keyed on the resolved
    // model PATH so switching models starts over rather than inheriting another model's triangle indices.
    // Deliberately not keyed on the rendered triangle count: screen-space subdivision makes that vary with
    // the camera, which reset the accumulation mid-orbit and reintroduced the very instability this fixes.
    // See the call site for why this is accumulated rather than recomputed each frame.
    private static string? _decalBiasModelKey;
    private static HashSet<int>? _decalBiasAccumulated;
    // Diagnostic only (KHDEBUG_DECALBIAS=1): the actual depth gaps of pairs the classifier matched, so the
    // acceptance epsilon can be chosen from measurements instead of guessed.
    private static readonly List<float>? _decalGapSamples =
        Environment.GetEnvironmentVariable("KHDEBUG_DECALBIAS") == "1" ? new List<float>() : null;

    private static HashSet<int>? AccumulateDecalBiasedTriangles(HashSet<int>? found, string modelKey)
    {
        if (!string.Equals(_decalBiasModelKey, modelKey, StringComparison.Ordinal))
        {
            _decalBiasModelKey = modelKey;
            _decalBiasAccumulated = null;
        }
        if (found is { Count: > 0 })
        {
            _decalBiasAccumulated ??= new HashSet<int>();
            _decalBiasAccumulated.UnionWith(found);
        }
        if (Environment.GetEnvironmentVariable("KHDEBUG_DECALBIAS") == "1")
        {
            string biasLine = $"DECALBIAS-STABLE accumulated={_decalBiasAccumulated?.Count ?? 0} thisFrame={found?.Count ?? 0}";
            Console.Error.WriteLine(biasLine);
            // KHDemo is a WinExe with no console, so Console.Error is discarded there.
            try
            {
                System.IO.File.AppendAllText("khdemo.timing.log", biasLine + System.Environment.NewLine);
            }
            catch (System.IO.IOException) { }
            catch (System.UnauthorizedAccessException) { }
        }
        return _decalBiasAccumulated;
    }

    private static HashSet<int>? FindNearCoincidentDecalTriangles(
        List<IntPtr> textureOrder,
        Dictionary<IntPtr, List<ModelRenderTriangle>> batchesByTexture)
    {
        const int MaxCandidateBatchTriangles = 2500;
        const int MaxTotalComparisons = 200_000;
        // How flush a pair must be to count as decal-vs-host. Was 1.0, which is 10-25x looser than every
        // real decal gap it exists to catch (Aliens ~0.042, Ms. Pac-Man T-molding ~0.11) -- and that
        // matters because the bias applied downstream is a FLAT 0.8. A pair separated by more than 0.8 that
        // still qualifies gets shoved PAST its neighbour, inverting an ordering that was already correct.
        //
        // Centipede is exactly that. Its curved CRT (`amonitor-d`) genuinely passes THROUGH the flat
        // `bezel` plane, so the two are a real intersection, not a decal lying flush on a wall. Measured
        // over a rotating capture (KHDEBUG_DECALBIAS=1), its matched pairs sit at median 0.43-0.64 and max
        // ~0.98 -- and every one was being biased 0.8. Whole triangles flipped in front of the bezel while
        // their neighbours stayed behind, which is why the monitor's edge rendered as a STAIRCASE where
        // 3ds Max shows a smooth curve. That is the long-standing "gameplay image appears to be floating"
        // report.
        //
        // 0.2 sits between the two populations: comfortably above the real decal gaps it must keep
        // (0.042, 0.11) and well below Centipede's median. Chosen from the measurements above, not tuned
        // by eye.
        // KHDEBUG_DECAL_EPSILON=<float> overrides it, so this threshold can be A/B'd against the old 1.0
        // (or any other value) without a rebuild.
        float DepthProximityEpsilon = 0.2f;
        if (Environment.GetEnvironmentVariable("KHDEBUG_DECAL_EPSILON") is string epsilonText &&
            float.TryParse(epsilonText, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float epsilonOverride) &&
            epsilonOverride > 0f)
        {
            DepthProximityEpsilon = epsilonOverride;
        }


        float BatchPrefilterMargin = DepthProximityEpsilon * 4.0f;
        int batchCount = textureOrder.Count;
        Span<float> minX = batchCount <= 64 ? stackalloc float[batchCount] : new float[batchCount];
        Span<float> minY = batchCount <= 64 ? stackalloc float[batchCount] : new float[batchCount];
        Span<float> maxX = batchCount <= 64 ? stackalloc float[batchCount] : new float[batchCount];
        Span<float> maxY = batchCount <= 64 ? stackalloc float[batchCount] : new float[batchCount];
        Span<float> minDepth = batchCount <= 64 ? stackalloc float[batchCount] : new float[batchCount];
        Span<float> maxDepth = batchCount <= 64 ? stackalloc float[batchCount] : new float[batchCount];
        for (int b = 0; b < batchCount; b++)
        {
            List<ModelRenderTriangle> batch = batchesByTexture[textureOrder[b]];
            float bMinX = float.MaxValue, bMinY = float.MaxValue, bMaxX = float.MinValue, bMaxY = float.MinValue;
            float bMinDepth = float.MaxValue, bMaxDepth = float.MinValue;
            foreach (ModelRenderTriangle t in batch)
            {
                bMinX = Math.Min(bMinX, Math.Min(t.A.X, Math.Min(t.B.X, t.C.X)));
                bMaxX = Math.Max(bMaxX, Math.Max(t.A.X, Math.Max(t.B.X, t.C.X)));
                bMinY = Math.Min(bMinY, Math.Min(t.A.Y, Math.Min(t.B.Y, t.C.Y)));
                bMaxY = Math.Max(bMaxY, Math.Max(t.A.Y, Math.Max(t.B.Y, t.C.Y)));
                bMinDepth = Math.Min(bMinDepth, t.MinDepth);
                bMaxDepth = Math.Max(bMaxDepth, t.MaxDepth);
            }
            minX[b] = bMinX;
            minY[b] = bMinY;
            maxX[b] = bMaxX;
            maxY[b] = bMaxY;
            minDepth[b] = bMinDepth;
            maxDepth[b] = bMaxDepth;
        }

        HashSet<int>? biased = null;
        int comparisonsUsed = 0;
        for (int i = 0; i < batchCount && comparisonsUsed < MaxTotalComparisons; i++)
        {
            List<ModelRenderTriangle> batchI = batchesByTexture[textureOrder[i]];
            if (batchI.Count > MaxCandidateBatchTriangles)
            {
                continue;
            }

            for (int j = i + 1; j < batchCount && comparisonsUsed < MaxTotalComparisons; j++)
            {
                List<ModelRenderTriangle> batchJ = batchesByTexture[textureOrder[j]];
                if (batchJ.Count > MaxCandidateBatchTriangles)
                {
                    continue;
                }

                bool aabbOverlap = minX[i] <= maxX[j] && minX[j] <= maxX[i] && minY[i] <= maxY[j] && minY[j] <= maxY[i];
                bool depthClose = minDepth[i] <= maxDepth[j] + BatchPrefilterMargin && minDepth[j] <= maxDepth[i] + BatchPrefilterMargin;
                if (!aabbOverlap || !depthClose)
                {
                    continue;
                }

                List<ModelRenderTriangle> smaller = batchI.Count <= batchJ.Count ? batchI : batchJ;
                List<ModelRenderTriangle> larger = batchI.Count <= batchJ.Count ? batchJ : batchI;

                foreach (ModelRenderTriangle st in smaller)
                {
                    if (comparisonsUsed >= MaxTotalComparisons)
                    {
                        break;
                    }

                    float sMinX = Math.Min(st.A.X, Math.Min(st.B.X, st.C.X));
                    float sMaxX = Math.Max(st.A.X, Math.Max(st.B.X, st.C.X));
                    float sMinY = Math.Min(st.A.Y, Math.Min(st.B.Y, st.C.Y));
                    float sMaxY = Math.Max(st.A.Y, Math.Max(st.B.Y, st.C.Y));
                    foreach (ModelRenderTriangle lt in larger)
                    {
                        comparisonsUsed++;
                        if (comparisonsUsed >= MaxTotalComparisons)
                        {
                            break;
                        }

                        float lMinX = Math.Min(lt.A.X, Math.Min(lt.B.X, lt.C.X));
                        float lMaxX = Math.Max(lt.A.X, Math.Max(lt.B.X, lt.C.X));
                        if (sMaxX < lMinX || lMaxX < sMinX)
                        {
                            continue;
                        }

                        float lMinY = Math.Min(lt.A.Y, Math.Min(lt.B.Y, lt.C.Y));
                        float lMaxY = Math.Max(lt.A.Y, Math.Max(lt.B.Y, lt.C.Y));
                        if (sMaxY < lMinY || lMaxY < sMinY)
                        {
                            continue;
                        }
                        // Real depth proximity, not screen-space alone -- a genuinely flush decal-vs-host
                        // pair sits within a small fraction of a world unit (documented real gaps: Aliens
                        // ~0.042, Ms. Pac-Man T-molding ~0.11); Mr. Do's real 6-8 unit gap must NOT qualify
                        // -- that decal is legitimately farther back and must keep losing the depth test.
                        float pairGap = Math.Abs(st.AverageDepth - lt.AverageDepth);
                        if (pairGap > DepthProximityEpsilon)
                        {
                            continue;
                        }

                        if (_decalGapSamples is not null)
                        {
                            _decalGapSamples.Add(pairGap);
                        }

                        biased ??= new HashSet<int>();
                        biased.Add(st.SourceTriangleIndex);
                    }
                }
            }
        }
        // KHDEBUG_DECALBIAS=1: reports how many triangles got the near-coincident decal bias this frame and
        // how much of the comparison budget was spent. If either oscillates frame to frame, the bias is
        // being applied inconsistently, which would itself present as flicker.
        if (Environment.GetEnvironmentVariable("KHDEBUG_DECALBIAS") == "1")
        {
            string gaps = "";
            if (_decalGapSamples is { Count: > 0 })
            {
                List<float> sorted = new(_decalGapSamples);
                sorted.Sort();
                gaps = $" gap min={sorted[0]:F4} p50={sorted[sorted.Count / 2]:F4} max={sorted[^1]:F4} n={sorted.Count}";
            }
            Console.Error.WriteLine($"DECALBIAS biased={biased?.Count ?? 0} comparisons={comparisonsUsed} batches={batchCount}{gaps}");
            _decalGapSamples?.Clear();
        }
        return biased;
    }

    private static readonly bool TextureLogEnabled = Environment.GetEnvironmentVariable("KHDEBUG_TEXTURE_LOG") == "1";

    private ModelMaterialRenderData[] ResolveModelMaterialRenderData(
        IntPtr renderer,
        string modelPath,
        ModelMesh mesh,
        UIShape shape,
        out bool texturesPending)
    {
        texturesPending = false;
        int materialCount = Math.Max(
            Math.Max(mesh.MaterialTextureFiles.Length, mesh.MaterialNames.Length),
            Math.Max(mesh.MaterialColors.Length, mesh.MaterialOpacities.Length));
        if (materialCount == 0)
        {
            return Array.Empty<ModelMaterialRenderData>();
        }

        ModelMaterialRenderData[] resolved = new ModelMaterialRenderData[materialCount];
        for (int index = 0; index < materialCount; index++)
        {
            Color diffuseColor = index < mesh.MaterialColors.Length
                ? ToColor(mesh.MaterialColors[index])
                : Color.White;
            string materialName = index < mesh.MaterialNames.Length
                ? mesh.MaterialNames[index]
                : string.Empty;
            float materialOpacity = index < mesh.MaterialOpacities.Length
                ? Math.Clamp(mesh.MaterialOpacities[index], 0.0f, 1.0f)
                : 1.0f;
            int paintPriority = 0;

            TextureEntry? textureEntry = null;
            bool textureIsOpaque = false;
            bool textureHasAlpha = false;
            Color textureFallbackColor = Color.Transparent;
            Vector2 uvOffset = Vector2.Zero;
            Vector2 uvScale = Vector2.One;
            if (index < mesh.MaterialTextureFiles.Length)
            {
                string textureToken = mesh.MaterialTextureFiles[index];
                string? texturePath = TryResolveGameImageTextureToken(textureToken, out TextureSourceKind gameImageKind)
                    ? ResolveGameImageMaterialTexturePath(shape, gameImageKind)
                    : ResolveModelMaterialTexturePath(modelPath, textureToken);
                if (!string.IsNullOrWhiteSpace(texturePath) &&
                    !TryUsePreparedModelTexture(renderer, texturePath, ResolveModelMaterialUvTransform(mesh, index)))
                {
                    // Being decoded on another thread (UseMultipleCores). The other materials' textures are still
                    // started this frame, so they all decode at the same time.
                    texturesPending = true;
                }
                else if (!string.IsNullOrWhiteSpace(texturePath))
                {
                    // KHDEBUG_TEXTURE_LOG=1: how long a texture's first use takes on this thread (decoding it for the
                    // alpha/average-colour scan, then decoding it again and uploading it as a GPU texture).
                    bool fallbackCached = _modelTextureFallbackCache.ContainsKey(texturePath);
                    int texturesBefore = _imageTextureCache.Count;
                    long textureLogStart = TextureLogEnabled ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                    ModelTextureFallbackData fallbackData = ResolveModelTextureFallbackData(texturePath);
                    long textureLogScanned = TextureLogEnabled ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                    // A cutout is opaque WITH HOLES, not a translucent surface. Saying it "has alpha"
                    // excluded it from opaque batching (TryDrawModelShape) and made the paint sort treat
                    // it as see-through (IsModelRenderTriangleTranslucent) -- and, critically, kept it out
                    // of FindNearCoincidentDecalTriangles entirely, which only ever looks at opaque
                    // batches. So a bezel decal lying flush against the cabinet front could never receive
                    // the near-coincident depth bias meant for exactly that situation, and was left to be
                    // ordered by a near-tie. Defender's `defender_alpha` bezel quad and Arkanoid's
                    // `arkanoid-bezel` are both this shape, and both were reported flickering.
                    // Must agree with the GPU pipeline choice (see Sdl3GpuDraw's `modelIgnoresTextureAlpha`):
                    // a diffuse map's alpha is not opacity, so a model texture never makes a surface
                    // translucent on its own. Disagreeing here would sort a surface as see-through while
                    // drawing it opaque.
                    textureHasAlpha = Environment.GetEnvironmentVariable("KHDEBUG_DIFFUSE_ALPHA_IS_OPACITY") == "1"
                        && !fallbackData.IsOpaque && !fallbackData.IsCutout;
                    textureIsOpaque = false;
                    textureFallbackColor = fallbackData.AverageColor;
                    ModelMaterialUvTransform uvTransform = ResolveModelMaterialUvTransform(mesh, index);
                    if (uvTransform.RequiresTiledTexture &&
                        TryGetTiledModelTexture(renderer, texturePath, uvTransform.RepeatColumns, uvTransform.RepeatRows, out TextureEntry? tiledEntry) &&
                        tiledEntry is not null)
                    {
                        textureEntry = tiledEntry;
                        uvOffset = uvTransform.Offset;
                        uvScale = uvTransform.Scale;
                    }
                    else if (TryGetImageTexture(renderer, texturePath, out TextureEntry? loadedEntry) &&
                             loadedEntry is not null)
                    {
                        textureEntry = loadedEntry;
                        // Shared with any skin element showing the same image (the default model's
                        // __G_SNAP__ screen uses the snaps other skins draw at partial opacity).
                        ResetTextureModulation(loadedEntry.Texture);
                        if (!uvTransform.RequiresTiledTexture && !uvTransform.IsIdentity)
                        {
                            uvOffset = uvTransform.Offset;
                            uvScale = uvTransform.Scale;
                        }
                    }
                    if (TextureLogEnabled && (!fallbackCached || _imageTextureCache.Count != texturesBefore))
                    {
                        long textureLogEnd = System.Diagnostics.Stopwatch.GetTimestamp();
                        Console.Error.WriteLine(string.Create(
                            System.Globalization.CultureInfo.InvariantCulture,
                            $"TRACE model texture: {Path.GetFileName(texturePath)} scan={System.Diagnostics.Stopwatch.GetElapsedTime(textureLogStart, textureLogScanned).TotalMilliseconds:0.0}ms texture={System.Diagnostics.Stopwatch.GetElapsedTime(textureLogScanned, textureLogEnd).TotalMilliseconds:0.0}ms total={System.Diagnostics.Stopwatch.GetElapsedTime(textureLogStart, textureLogEnd).TotalMilliseconds:0.0}ms"));
                    }

                    if (_debugModels > 0)
                    {
                        _logInfo($"Model material '{materialName}': token='{textureToken}' resolvedPath='{texturePath}' tiled(cols={uvTransform.RepeatColumns},rows={uvTransform.RepeatRows}) textureBound={textureEntry is not null}.");
                    }
                }
                else if (_debugModels > 0)
                {
                    _logInfo($"Model material '{materialName}': token='{textureToken}' FAILED to resolve to a file.");
                }
            }

            resolved[index] = new ModelMaterialRenderData(textureEntry, materialName, diffuseColor, textureIsOpaque, textureHasAlpha, textureFallbackColor, uvOffset, uvScale, materialOpacity, paintPriority);
        }

        return texturesPending ? Array.Empty<ModelMaterialRenderData>() : resolved;
    }

    // UseMultipleCores: a model texture's first use no longer decodes it on the render thread (twice: once for
    // ResolveModelTextureFallbackData's scan, once for the GPU texture). A thread-pool thread decodes it once and
    // computes the scan from the same pixels, and tiles it when the material repeats it; the render thread only
    // uploads the result to the GPU, which only it may do. The results are exactly what the synchronous path
    // produces: the same decoder, the same scan, the same tiling, stored under the same cache keys, after which
    // the usual code finds them cached. Textures of the models next to the selection are prepared ahead of time
    // (PrefetchNeighborModels).
    private sealed class PreparedModelTexture
    {
        public RasterImageLoader.TexturePixels? Pixels;
        public RasterImageLoader.TexturePixels? TiledPixels;
        public ModelTextureFallbackData Fallback;
    }

    private sealed class ModelTexturePreparation
    {
        public ModelTexturePreparation(Func<PreparedModelTexture> prepare)
        {
            Task = new Lazy<Task<PreparedModelTexture>>(() => System.Threading.Tasks.Task.Run(prepare));
            CreatedTicks = Environment.TickCount64;
        }

        public Lazy<Task<PreparedModelTexture>> Task { get; }

        public long CreatedTicks { get; }
    }

    // Prepared textures nobody has used yet (a prefetched game that was skipped past) are dropped after this long
    // once there are more than ModelTexturePreparationLimit of them.
    private const int ModelTexturePreparationLimit = 64;
    private const long ModelTexturePreparationMaxAgeMilliseconds = 120_000;
    private readonly ConcurrentDictionary<string, ModelTexturePreparation> _modelTexturePreparations = new(StringComparer.OrdinalIgnoreCase);

    // True when the texture can be used now: it is cached, its prepared pixels were just uploaded, or the
    // synchronous path should load it (UseMultipleCores off, or a kind of image only that path handles). False
    // while it is still being prepared on another thread.
    private bool TryUsePreparedModelTexture(IntPtr renderer, string texturePath, ModelMaterialUvTransform uvTransform)
    {
        if (!_useMultipleCores ||
            !SDL.IsCanvasHandle(renderer) ||
            Path.GetExtension(texturePath).Equals(".swf", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        Color? explicitColorKey = ResolveExplicitColorKey(UiBlendMode.SourceAlpha, null);
        if (explicitColorKey.HasValue || ShouldApplySampledPixelAlphaColorKey(UiBlendMode.SourceAlpha, explicitColorKey))
        {
            return true;
        }

        int repeatColumns = Math.Clamp(uvTransform.RepeatColumns, 1, ModelTiledTextureMaxRepeatsPerAxis);
        int repeatRows = Math.Clamp(uvTransform.RepeatRows, 1, ModelTiledTextureMaxRepeatsPerAxis);
        bool tiled = uvTransform.RequiresTiledTexture && (repeatColumns > 1 || repeatRows > 1);
        string plainKey = BuildImageCacheKey(texturePath, null, null);
        string tiledKey = string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{texturePath}|modeltile:{repeatColumns}x{repeatRows}");
        string textureKey = tiled ? tiledKey : plainKey;
        string preparationKey = tiled ? tiledKey : texturePath;
        bool textureDone = _imageTextureCache.ContainsKey(textureKey) || _failedImagePaths.Contains(textureKey);
        if (textureDone && _modelTextureFallbackCache.ContainsKey(texturePath))
        {
            _modelTexturePreparations.TryRemove(preparationKey, out _);
            return true;
        }

        Task<PreparedModelTexture> task = StartModelTexturePreparation(texturePath, tiled ? repeatColumns : 1, tiled ? repeatRows : 1);
        if (!task.IsCompleted)
        {
            return false;
        }

        _modelTexturePreparations.TryRemove(preparationKey, out _);
        if (!task.IsCompletedSuccessfully)
        {
            // Let the synchronous path load it, and report whatever goes wrong there.
            return true;
        }

        PreparedModelTexture prepared = task.Result;
        long uploadLogStart = TextureLogEnabled ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        _modelTextureFallbackCache.TryAdd(texturePath, prepared.Fallback);
        if (!textureDone)
        {
            if (tiled)
            {
                if (prepared.TiledPixels is not null)
                {
                    AddPreparedModelTexture(renderer, tiledKey, prepared.TiledPixels);
                    if (_imageTextureCache.ContainsKey(tiledKey))
                    {
                        _logInfo($"Model texture tiling: {Path.GetFileName(texturePath)} repeated {repeatColumns}x{repeatRows} into {prepared.TiledPixels.Width}x{prepared.TiledPixels.Height}.");
                    }
                }
                else
                {
                    // As TryGetTiledModelTexture does when tiling fails: the material then uses the plain texture.
                    _failedImagePaths.Add(tiledKey);
                }
            }

            if ((!tiled || prepared.TiledPixels is null) &&
                !_imageTextureCache.ContainsKey(plainKey) &&
                !_failedImagePaths.Contains(plainKey))
            {
                if (prepared.Pixels is not null)
                {
                    AddPreparedModelTexture(renderer, plainKey, prepared.Pixels);
                }
                else
                {
                    _failedImagePaths.Add(plainKey);
                }
            }
        }

        if (TextureLogEnabled)
        {
            Console.Error.WriteLine(string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"TRACE model texture upload: {Path.GetFileName(texturePath)} {System.Diagnostics.Stopwatch.GetElapsedTime(uploadLogStart).TotalMilliseconds:0.0}ms"));
        }

        return true;
    }

    private void AddPreparedModelTexture(IntPtr renderer, string cacheKey, RasterImageLoader.TexturePixels pixels)
    {
        IntPtr texture = CreateTextureFromPixels(renderer, pixels);
        if (texture == IntPtr.Zero)
        {
            _failedImagePaths.Add(cacheKey);
            return;
        }

        _imageTextureCache[cacheKey] = new TextureEntry(texture, pixels.Width, pixels.Height, Environment.TickCount64);
    }

    // Starts preparing a texture on a thread-pool thread, or returns the preparation already running. Safe to call
    // from any thread.
    private Task<PreparedModelTexture> StartModelTexturePreparation(string texturePath, int repeatColumns, int repeatRows)
    {
        bool tiled = repeatColumns > 1 || repeatRows > 1;
        string preparationKey = tiled
            ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{texturePath}|modeltile:{repeatColumns}x{repeatRows}")
            : texturePath;
        if (_modelTexturePreparations.Count > ModelTexturePreparationLimit)
        {
            long now = Environment.TickCount64;
            foreach (KeyValuePair<string, ModelTexturePreparation> stale in _modelTexturePreparations)
            {
                if (now - stale.Value.CreatedTicks > ModelTexturePreparationMaxAgeMilliseconds &&
                    stale.Value.Task.IsValueCreated &&
                    stale.Value.Task.Value.IsCompleted)
                {
                    _modelTexturePreparations.TryRemove(stale.Key, out _);
                }
            }
        }

        return _modelTexturePreparations
            .GetOrAdd(preparationKey, _ => new ModelTexturePreparation(() => PrepareModelTexture(texturePath, repeatColumns, repeatRows)))
            .Task.Value;
    }

    // Runs on a thread-pool thread: decodes as TryGetImageTexture and TryGetTiledModelTexture do, and scans as
    // ResolveModelTextureFallbackData does.
    private static PreparedModelTexture PrepareModelTexture(string texturePath, int repeatColumns, int repeatRows)
    {
        long logStart = TextureLogEnabled ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        TryLoadRasterTexturePixels(texturePath, usePixelAlphaColorKey: false, pixelAlphaPosition: 0, explicitColorKey: null, out RasterImageLoader.TexturePixels? pixels);
        // The scan reads the file through RasterImageLoader directly, as ResolveModelTextureFallbackData does;
        // for anything but an SVG that is the decode above.
        RasterImageLoader.TexturePixels? scanPixels = Path.GetExtension(texturePath).Equals(".svg", StringComparison.OrdinalIgnoreCase)
            ? RasterImageLoader.LoadTexturePixels(texturePath)
            : pixels;
        PreparedModelTexture prepared = new PreparedModelTexture
        {
            Pixels = pixels,
            TiledPixels = pixels is not null && (repeatColumns > 1 || repeatRows > 1)
                ? RasterImageLoader.CreateTiledTexturePixels(pixels, repeatColumns, repeatRows, ModelTiledTextureMaxDimension)
                : null,
            Fallback = ComputeModelTextureFallbackData(scanPixels)
        };
        if (TextureLogEnabled)
        {
            Console.Error.WriteLine(string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"TRACE model texture prepared in background: {Path.GetFileName(texturePath)} {System.Diagnostics.Stopwatch.GetElapsedTime(logStart).TotalMilliseconds:0.0}ms"));
        }

        return prepared;
    }

    // Prefetch: prepares the textures of a decoded model, other than the ones that show the game's own images
    // (those depend on the shape). Runs on a thread-pool thread.
    private void PrefetchModelTextures(string modelPath, ModelMesh mesh)
    {
        for (int index = 0; index < mesh.MaterialTextureFiles.Length; index++)
        {
            string textureToken = mesh.MaterialTextureFiles[index];
            if (TryResolveGameImageTextureToken(textureToken, out _))
            {
                continue;
            }

            string? texturePath = ResolveModelMaterialTexturePath(modelPath, textureToken);
            if (string.IsNullOrWhiteSpace(texturePath) ||
                Path.GetExtension(texturePath).Equals(".swf", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            ModelMaterialUvTransform uvTransform = ResolveModelMaterialUvTransform(mesh, index);
            int repeatColumns = Math.Clamp(uvTransform.RepeatColumns, 1, ModelTiledTextureMaxRepeatsPerAxis);
            int repeatRows = Math.Clamp(uvTransform.RepeatRows, 1, ModelTiledTextureMaxRepeatsPerAxis);
            bool tiled = uvTransform.RequiresTiledTexture && (repeatColumns > 1 || repeatRows > 1);
            StartModelTexturePreparation(texturePath, tiled ? repeatColumns : 1, tiled ? repeatRows : 1);
        }
    }

    private ModelTextureFallbackData ResolveModelTextureFallbackData(string texturePath)
    {
        if (_modelTextureFallbackCache.TryGetValue(texturePath, out ModelTextureFallbackData cached))
        {
            return cached;
        }

        ModelTextureFallbackData resolved = ComputeModelTextureFallbackData(RasterImageLoader.LoadTexturePixels(texturePath));
        _modelTextureFallbackCache[texturePath] = resolved;
        return resolved;
    }

    private static ModelTextureFallbackData ComputeModelTextureFallbackData(RasterImageLoader.TexturePixels? pixels)
    {
        bool isOpaque = false;
        long partialAlphaTexels = 0;
        long alphaTexels = 0;
        long totalBlue = 0;
        long totalGreen = 0;
        long totalRed = 0;
        long totalPixels = 0;
        if (pixels is not null &&
            pixels.Width > 0 &&
            pixels.Height > 0 &&
            pixels.Stride >= pixels.Width * 4)
        {
            isOpaque = true;
            // Scan every texel rather than stopping at the first non-opaque one: telling a CUTOUT texture
            // (a decal with holes -- all-or-nothing alpha) apart from a genuinely translucent one needs the
            // whole distribution, not just "is there any alpha". Cached per path, so this runs once.
            for (int y = 0; y < pixels.Height; y++)
            {
                int rowOffset = y * pixels.Stride;
                for (int x = 0; x < pixels.Width; x++)
                {
                    int offset = rowOffset + (x * 4);
                    alphaTexels++;
                    if (pixels.Pixels[offset + 3] > 8 && pixels.Pixels[offset + 3] < 250)
                    {
                        partialAlphaTexels++;
                    }
                    // Same tolerant threshold as UploadTexture's own opacity scan: a strict != 255 check was already found and fixed there because compression/rounding
                    // artifacts routinely leave a handful of near-white pixels at alpha 253-254 in an
                    // otherwise fully opaque texture, which a strict check flags as "has alpha" for the
                    // WHOLE texture on account of one pixel. This is the same class of bug in a second,
                    // separate opacity scan that missed that fix -- confirmed to matter in practice here:
                    // it made TextureHasAlpha true for nearly every material on Phoenix (60,400 triangles),
                    // which excluded 99%+ of its triangles from the opaque-batching fast path added this
                    // session (see TryDrawModelShape's opaqueBatchesByTexture) and forced them all onto the
                    // slow one-draw-call-per-triangle path -- a major, silent performance cliff.
                    if (pixels.Pixels[offset + 3] < 250)
                    {
                        isOpaque = false;
                        continue;
                    }

                    totalBlue += pixels.Pixels[offset];
                    totalGreen += pixels.Pixels[offset + 1];
                    totalRed += pixels.Pixels[offset + 2];
                    totalPixels++;
                }
            }
        }

        Color averageColor = totalPixels > 0
            ? Color.FromArgb(
                255,
                (int)Math.Clamp(totalRed / totalPixels, 0, 255),
                (int)Math.Clamp(totalGreen / totalPixels, 0, 255),
                (int)Math.Clamp(totalBlue / totalPixels, 0, 255))
            : Color.Transparent;
        // Same 2%-fringe rule the GPU layer uses to pick the alpha-tested pipeline (see Sdl3GpuDraw's
        // ModelTranslucentAlphaThreshold/IsCutout) -- the two must agree, or a surface would be drawn
        // alpha-tested while still being treated as translucent for batching and paint order.
        bool isCutout = !isOpaque && alphaTexels > 0 && partialAlphaTexels * 50 < alphaTexels;
        return new ModelTextureFallbackData(isOpaque, averageColor, isCutout);
    }

    private static ModelMaterialUvTransform ResolveModelMaterialUvTransform(ModelMesh mesh, int materialIndex)
    {
        bool hasCoordinate = false;
        float minU = 0.0f;
        float minV = 0.0f;
        float maxU = 0.0f;
        float maxV = 0.0f;

        void IncludeCoordinate(int coordinateIndex)
        {
            if (coordinateIndex < 0 || coordinateIndex >= mesh.TextureCoordinates.Length)
            {
                return;
            }

            Vector2 uv = mesh.TextureCoordinates[coordinateIndex];
            if (!float.IsFinite(uv.X) || !float.IsFinite(uv.Y))
            {
                return;
            }

            if (!hasCoordinate)
            {
                minU = maxU = uv.X;
                minV = maxV = uv.Y;
                hasCoordinate = true;
                return;
            }

            minU = Math.Min(minU, uv.X);
            minV = Math.Min(minV, uv.Y);
            maxU = Math.Max(maxU, uv.X);
            maxV = Math.Max(maxV, uv.Y);
        }

        foreach (ModelTriangle triangle in mesh.Triangles)
        {
            if (triangle.MaterialIndex != materialIndex)
            {
                continue;
            }

            IncludeCoordinate(triangle.UVA);
            IncludeCoordinate(triangle.UVB);
            IncludeCoordinate(triangle.UVC);
        }

        if (!hasCoordinate)
        {
            return new ModelMaterialUvTransform(Vector2.Zero, Vector2.One, 1, 1);
        }

        // Out-of-range UVs are authored texture repeats, including small excursions.
        // Clamping individual corners changes interpolation throughout the triangle,
        // bending straight artwork across neighboring faces. Cover the full range
        // with the tiled texture and retain the coordinates' affine relationship.
        if (minU >= 0 && minV >= 0 && maxU <= 1 && maxV <= 1)
        {
            return new ModelMaterialUvTransform(Vector2.Zero, Vector2.One, 1, 1);
        }

        int minTileU = (int)Math.Floor(minU);
        int minTileV = (int)Math.Floor(minV);
        int maxTileU = (int)Math.Ceiling(maxU);
        int maxTileV = (int)Math.Ceiling(maxV);
        int repeatColumns = Math.Clamp(maxTileU - minTileU, 1, ModelTiledTextureMaxRepeatsPerAxis);
        int repeatRows = Math.Clamp(maxTileV - minTileV, 1, ModelTiledTextureMaxRepeatsPerAxis);
        Vector2 offset = new(minTileU, minTileV);
        Vector2 scale = new(
            1.0f / Math.Max(1, repeatColumns),
            1.0f / Math.Max(1, repeatRows));
        return new ModelMaterialUvTransform(offset, scale, repeatColumns, repeatRows);
    }

    private bool TryDrawTexturedModelTriangle(
        IntPtr renderer,
        ModelMesh mesh,
        ProjectedModelTriangle projectedTriangle,
        PointF a,
        PointF b,
        PointF c,
        float depthA,
        float depthB,
        float depthC,
        float opacity,
        ModelMaterialRenderData[] resolvedMaterials,
        out Color materialColor)
    {
        materialColor = Color.Empty;
        if (projectedTriangle.SourceTriangleIndex < 0 || projectedTriangle.SourceTriangleIndex >= mesh.Triangles.Length)
        {
            return false;
        }

        ModelTriangle sourceTriangle = mesh.Triangles[projectedTriangle.SourceTriangleIndex];
        if (sourceTriangle.MaterialIndex >= 0 &&
            sourceTriangle.MaterialIndex < resolvedMaterials.Length)
        {
            materialColor = resolvedMaterials[sourceTriangle.MaterialIndex].DiffuseColor;
        }

        if (sourceTriangle.MaterialIndex < 0 ||
            sourceTriangle.MaterialIndex >= resolvedMaterials.Length ||
            resolvedMaterials[sourceTriangle.MaterialIndex].Texture is null ||
            sourceTriangle.UVA < 0 ||
            sourceTriangle.UVB < 0 ||
            sourceTriangle.UVC < 0 ||
            sourceTriangle.UVA >= mesh.TextureCoordinates.Length ||
            sourceTriangle.UVB >= mesh.TextureCoordinates.Length ||
            sourceTriangle.UVC >= mesh.TextureCoordinates.Length)
        {
            return false;
        }

        TextureEntry textureEntry = resolvedMaterials[sourceTriangle.MaterialIndex].Texture!;

        ModelMaterialRenderData materialRenderData = resolvedMaterials[sourceTriangle.MaterialIndex];
        Vector2 uvA = TransformModelTextureCoordinate(mesh.TextureCoordinates[sourceTriangle.UVA], materialRenderData);
        Vector2 uvB = TransformModelTextureCoordinate(mesh.TextureCoordinates[sourceTriangle.UVB], materialRenderData);
        Vector2 uvC = TransformModelTextureCoordinate(mesh.TextureCoordinates[sourceTriangle.UVC], materialRenderData);
        float textureLight = Math.Clamp(0.62f + (projectedTriangle.LightAmount * 0.38f), 0.35f, 1.0f);
        byte textureIntensity = (byte)Math.Clamp(
            (int)Math.Round(textureLight * 255.0f, MidpointRounding.AwayFromZero),
            0,
            255);
        byte textureAlpha = (byte)Math.Clamp(
            (int)Math.Round(materialRenderData.Opacity * 255.0f, MidpointRounding.AwayFromZero),
            0,
            255);
        Color texturedShade = Color.FromArgb(textureAlpha, textureIntensity, textureIntensity, textureIntensity);
        SDL.FColor shadedVertexColor = ToSdlFColor(ApplyOpacity(texturedShade, opacity));

        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        int subdivision = 1;
        if (subdivision <= 1)
        {
            SDL.Vertex[] vertices =
            [
                CreateModelTextureVertex(a, uvA, shadedVertexColor),
                CreateModelTextureVertex(b, uvB, shadedVertexColor),
                CreateModelTextureVertex(c, uvC, shadedVertexColor)
            ];

            int[] indices = [0, 1, 2];
            return SDL.RenderGeometry(renderer, textureEntry.Texture, vertices, vertices.Length, indices, indices.Length);
        }

        return DrawSubdividedTexturedModelTriangle(
            renderer,
            textureEntry.Texture,
            a,
            b,
            c,
            uvA,
            uvB,
            uvC,
            depthA,
            depthB,
            depthC,
            shadedVertexColor,
            subdivision);
    }

    private static bool DrawSubdividedTexturedModelTriangle(
        IntPtr renderer,
        IntPtr texture,
        PointF a,
        PointF b,
        PointF c,
        Vector2 uvA,
        Vector2 uvB,
        Vector2 uvC,
        float depthA,
        float depthB,
        float depthC,
        SDL.FColor color,
        int subdivision)
    {
        int vertexCount = ((subdivision + 1) * (subdivision + 2)) / 2;
        SDL.Vertex[] vertices = new SDL.Vertex[vertexCount];
        int[] vertexIndexByGrid = new int[(subdivision + 1) * (subdivision + 1)];
        Array.Fill(vertexIndexByGrid, -1);

        int vertexIndex = 0;
        for (int i = 0; i <= subdivision; i++)
        {
            for (int j = 0; j <= subdivision - i; j++)
            {
                float weightB = i / (float)subdivision;
                float weightC = j / (float)subdivision;
                float weightA = 1.0f - weightB - weightC;
                PointF position = InterpolatePoint(a, b, c, weightA, weightB, weightC);
                Vector2 texCoord = InterpolatePerspectiveCorrectUv(
                    uvA,
                    uvB,
                    uvC,
                    depthA,
                    depthB,
                    depthC,
                    weightA,
                    weightB,
                    weightC);

                float interpolatedDepth = (depthA * weightA) + (depthB * weightB) + (depthC * weightC);
                vertices[vertexIndex] = CreateModelTextureVertex(
                    position,
                    texCoord,
                    color,
                    interpolatedDepth);
                vertexIndexByGrid[GetSubdividedTriangleGridIndex(i, j, subdivision)] = vertexIndex;
                vertexIndex++;
            }
        }

        List<int> indices = new List<int>(subdivision * subdivision * 6);
        for (int i = 0; i < subdivision; i++)
        {
            for (int j = 0; j < subdivision - i; j++)
            {
                int v0 = vertexIndexByGrid[GetSubdividedTriangleGridIndex(i, j, subdivision)];
                int v1 = vertexIndexByGrid[GetSubdividedTriangleGridIndex(i + 1, j, subdivision)];
                int v2 = vertexIndexByGrid[GetSubdividedTriangleGridIndex(i, j + 1, subdivision)];
                indices.Add(v0);
                indices.Add(v1);
                indices.Add(v2);

                if (j < subdivision - i - 1)
                {
                    int v3 = vertexIndexByGrid[GetSubdividedTriangleGridIndex(i + 1, j + 1, subdivision)];
                    indices.Add(v1);
                    indices.Add(v3);
                    indices.Add(v2);
                }
            }
        }

        return SDL.RenderGeometry(renderer, texture, vertices, vertices.Length, indices.ToArray(), indices.Count);
    }

    private static SDL.Vertex CreateModelTextureVertex(
        PointF position,
        Vector2 texCoord,
        SDL.FColor color,
        float depth = 0.0f,
        float depthBias = 0.0f)
        => new()
        {
            Position = new SDL.FPoint { X = position.X, Y = position.Y },
            Color = color,
            TexCoord = new SDL.FPoint { X = texCoord.X, Y = texCoord.Y },
            Depth = depth,
            DepthBias = depthBias
        };

    private static int ResolveModelTextureSubdivision(
        PointF a,
        PointF b,
        PointF c,
        float depthA,
        float depthB,
        float depthC)
    {
        float area = Math.Abs(
            ((b.X - a.X) * (c.Y - a.Y)) -
            ((c.X - a.X) * (b.Y - a.Y))) * 0.5f;
        // Depth range is cheap to compute (a handful of float ops) -- it's the SUBDIVISION LOOP itself
        // (AddSubdividedModelRenderTriangles) that's expensive, not this. The old version skipped this
        // whole function's depth-range math whenever screen-space area was small, on the assumption that
        // a small triangle can't need perspective correction -- true for a triangle that's small because
        // it's genuinely tiny in world space (most of a model's screw/button/trim detail), but FALSE for
        // one that's small on screen because it's being viewed edge-on: a real ~30-unit-wide side-art
        // panel foreshortened to a sliver has a large depth range across it even though its projected
        // area is under the old 800px^2 cutoff, and got silently skipped -- confirmed via ground truth
        // (BOTH the Defender side-art diamond's geometry AND its UV data were verified byte-exact against
        // 3ds Max/meshop.getMapVert, so the visible warping wasn't a decode bug at all) and an A/B test
        // (forcing this function to always consider depth range fixed the warp cleanly). Now always
        // computes depthRange/byDepth and only takes the fast "no subdivision needed" exit when NEITHER
        // area nor depth range justifies it -- preserves the original performance intent for the true
        // common case (small AND flat) while fixing the real gap (small-on-screen but steep).
        float minDepth = Math.Max(1.0f, Math.Min(depthA, Math.Min(depthB, depthC)));
        float maxDepth = Math.Max(minDepth, Math.Max(depthA, Math.Max(depthB, depthC)));
        float depthRange = (maxDepth - minDepth) / maxDepth;
        int byDepth = (int)Math.Ceiling(depthRange * 24.0f);
        // A "needle" triangle -- one real edge much longer than the triangle's own height across it --
        // can have a tiny AREA (area is base*height/2, and height is small for a sliver even when the
        // base is huge) while still spanning a large fraction of its material's UV range along that long
        // edge, entirely escaping both the area and depth-range checks above. Confirmed on Defender's
        // side-art diamond: the triangle covering the "DEFENDER" text (real UV span [0.21,1.0] on U alone)
        // has two close-together vertices and one far vertex -- small on-screen area, but real, visible
        // affine-interpolation distortion along its long axis regardless of viewing angle or subdivision
        // toggling (an A/B test with subdivision forced off showed identical distortion, since this
        // triangle was already skipping subdivision either way -- not evidence against this fix, since a
        // triangle already at the "no subdivision" outcome looks the same whether skipped by this
        // pre-existing gap or by a deliberate force-off). Longest-edge-squared vs area (not a fixed pixel
        // count) generalizes correctly across screen distances, matching the same reasoning already used
        // for depth range above.
        float ab2 = ((b.X - a.X) * (b.X - a.X)) + ((b.Y - a.Y) * (b.Y - a.Y));
        float bc2 = ((c.X - b.X) * (c.X - b.X)) + ((c.Y - b.Y) * (c.Y - b.Y));
        float ca2 = ((a.X - c.X) * (a.X - c.X)) + ((a.Y - c.Y) * (a.Y - c.Y));
        float longestEdgeSquared = Math.Max(ab2, Math.Max(bc2, ca2));
        // area == longestEdge*height/2, so height == 2*area/longestEdge; a triangle is a "needle" when
        // that height is small relative to the edge itself (height/edge < ~1/12, i.e. area is under
        // ~1/24th of longestEdge^2) -- comfortably below any real, roughly-proportioned triangle's own
        // ratio, so this doesn't fire for ordinary geometry, only genuine slivers.
        int byElongation = longestEdgeSquared > 2500.0f && area * 24.0f < longestEdgeSquared
            ? (int)Math.Ceiling(Math.Sqrt(longestEdgeSquared) / 60.0d)
            : 1;
        if (area < 800.0f && byDepth <= 1 && byElongation <= 1)
        {
            return 1;
        }

        int byArea = (int)Math.Ceiling(Math.Sqrt(area) / 90.0d);
        int minimumForLargeTexture = area switch
        {
            >= 48000.0f => 8,
            >= 12000.0f => 6,
            >= 3000.0f => 4,
            >= 800.0f => 2,
            _ => 1
        };
        int result = Math.Clamp(Math.Max(Math.Max(byArea, byDepth), Math.Max(byElongation, minimumForLargeTexture)), 1, ModelTextureMaxSubdivision);
        if (Environment.GetEnvironmentVariable("KHDEBUG_TRACE_SUBDIV") == "1")
        {
            Console.Error.WriteLine($"TRACE subdiv: area={area:F1} depthA={depthA:F1} depthB={depthB:F1} depthC={depthC:F1} depthRange={depthRange:F3} byArea={byArea} byDepth={byDepth} byElongation={byElongation} minForLarge={minimumForLargeTexture} result={result}");
        }

        return result;
    }

    private static int GetSubdividedTriangleGridIndex(int i, int j, int subdivision)
        => (i * (subdivision + 1)) + j;

    private static long MakeEdgeKey(int vertexIndex0, int vertexIndex1)
        => vertexIndex0 < vertexIndex1
            ? ((long)vertexIndex0 << 32) | (uint)vertexIndex1
            : ((long)vertexIndex1 << 32) | (uint)vertexIndex0;

    private static void UpdateEdgeMaxSubdivision(Dictionary<long, int> edgeMaxSubdivision, int vertexIndex0, int vertexIndex1, int value)
    {
        long key = MakeEdgeKey(vertexIndex0, vertexIndex1);
        if (!edgeMaxSubdivision.TryGetValue(key, out int existing) || value > existing)
        {
            edgeMaxSubdivision[key] = value;
        }
    }

    private static int GetEdgeMaxSubdivision(Dictionary<long, int> edgeMaxSubdivision, int vertexIndex0, int vertexIndex1)
        => edgeMaxSubdivision.TryGetValue(MakeEdgeKey(vertexIndex0, vertexIndex1), out int value) ? value : 1;

    private static PointF InterpolatePoint(PointF a, PointF b, PointF c, float weightA, float weightB, float weightC)
        => new(
            (a.X * weightA) + (b.X * weightB) + (c.X * weightC),
            (a.Y * weightA) + (b.Y * weightB) + (c.Y * weightC));

    private static Vector2 InterpolatePerspectiveCorrectUv(
        Vector2 uvA,
        Vector2 uvB,
        Vector2 uvC,
        float depthA,
        float depthB,
        float depthC,
        float weightA,
        float weightB,
        float weightC)
    {
        float invA = 1.0f / Math.Max(1.0f, depthA);
        float invB = 1.0f / Math.Max(1.0f, depthB);
        float invC = 1.0f / Math.Max(1.0f, depthC);
        float denominator = (weightA * invA) + (weightB * invB) + (weightC * invC);
        if (denominator <= 0.000001f)
        {
            return (uvA * weightA) + (uvB * weightB) + (uvC * weightC);
        }

        return ((uvA * weightA * invA) + (uvB * weightB * invB) + (uvC * weightC * invC)) / denominator;
    }

    private static Vector2 TransformModelTextureCoordinate(Vector2 textureCoordinate, ModelMaterialRenderData material)
    {
        Vector2 sanitized = new(
            SanitizeModelTextureCoordinateComponent(textureCoordinate.X),
            SanitizeModelTextureCoordinateComponent(textureCoordinate.Y));

        if (material.UvOffset == Vector2.Zero && material.UvScale == Vector2.One)
        {
            return sanitized;
        }

        Vector2 transformed = (new Vector2(
            SanitizeFiniteTextureCoordinateComponent(textureCoordinate.X),
            SanitizeFiniteTextureCoordinateComponent(textureCoordinate.Y)) - material.UvOffset) * material.UvScale;
        return new Vector2(
            ClampModelTextureEdge(transformed.X),
            ClampModelTextureEdge(transformed.Y));
    }

    private static Vector2 SanitizeModelTextureCoordinate(Vector2 textureCoordinate)
    {
        return new Vector2(
            SanitizeModelTextureCoordinateComponent(textureCoordinate.X),
            SanitizeModelTextureCoordinateComponent(textureCoordinate.Y));
    }

    private static float SanitizeModelTextureCoordinateComponent(float value)
    {
        return SanitizeFiniteTextureCoordinateComponent(value);
    }

    private static float SanitizeFiniteTextureCoordinateComponent(float value)
        => float.IsFinite(value) ? value : 0.0f;

    private static float ClampModelTextureEdge(float value)
    {
        if (!float.IsFinite(value))
        {
            return 0;
        }

        return Math.Clamp(value, 0, 1);
    }

    // A model material may name a per-game image instead of a file: `map_Kd __G_SNAP__` or
    // `map_Kd __G_MARQUEE__` (same token style as the skins' __G_YEAR__ text templates). The default
    // fallback model uses these so its screen and marquee show the selected game's own gameplay snap and
    // marquee. The image is resolved every frame, so it follows the list selection; when the game has no
    // such image the surface keeps its plain material colour.
    private static bool TryResolveGameImageTextureToken(string textureToken, out TextureSourceKind sourceKind)
    {
        string normalizedToken = Path.GetFileName(textureToken.Trim().Trim('"'));
        sourceKind = normalizedToken.ToUpperInvariant() switch
        {
            "__G_SNAP__" => TextureSourceKind.Snap,
            "__G_MARQUEE__" => TextureSourceKind.Marquee,
            _ => TextureSourceKind.Unknown
        };
        return sourceKind != TextureSourceKind.Unknown;
    }

    private string? ResolveGameImageMaterialTexturePath(UIShape shape, TextureSourceKind sourceKind)
        => _assetResolutionContext is null
            ? null
            : UiAssetResolver.ResolveGameImagePath(shape, sourceKind, _assetResolutionContext);

    private static string? ResolveModelMaterialTexturePath(string modelPath, string textureToken)
    {
        if (string.IsNullOrWhiteSpace(textureToken))
        {
            return null;
        }

        string normalizedToken = textureToken.Trim().Trim('"');
        if (normalizedToken.Length == 0)
        {
            return null;
        }

        if (Path.IsPathRooted(normalizedToken) && CaseInsensitivePath.TryResolveFile(normalizedToken, out string existingToken))
        {
            return existingToken;
        }

        // A texture token belongs to this specific model, so resolve it relative to the model's own
        // directory before considering anything relative to the process's working directory. Checking
        // the bare token against the working directory first (as this used to) means any file that
        // happens to share a texture's generic name there -- e.g. a stray "marquee.png" left over from
        // unpacking a *different* model's assets -- silently wins over the model's own, correct texture.
        string modelDirectory = Path.GetDirectoryName(modelPath) ?? Directory.GetCurrentDirectory();
        string relativeCandidate = Path.Combine(
            modelDirectory,
            normalizedToken.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar));
        if (CaseInsensitivePath.TryResolveFile(relativeCandidate, out string existingRelative))
        {
            return existingRelative;
        }

        string leafName = Path.GetFileName(normalizedToken);
        if (string.IsNullOrWhiteSpace(leafName))
        {
            return null;
        }

        string siblingCandidate = Path.Combine(modelDirectory, leafName);
        if (CaseInsensitivePath.TryResolveFile(siblingCandidate, out string existingSibling))
        {
            return existingSibling;
        }

        foreach (string aliasLeafName in EnumerateModelTextureAliasLeafNames(leafName))
        {
            string aliasCandidate = Path.Combine(modelDirectory, aliasLeafName);
            if (CaseInsensitivePath.TryResolveFile(aliasCandidate, out string existingAlias))
            {
                return existingAlias;
            }
        }

        return null;
    }

    private static IEnumerable<string> EnumerateModelTextureAliasLeafNames(string leafName)
    {
        string baseName = Path.GetFileNameWithoutExtension(leafName);
        string extension = Path.GetExtension(leafName);
        if (!string.IsNullOrWhiteSpace(extension))
        {
            yield return baseName + ".png";
            yield return baseName + ".jpg";
            yield return baseName + ".jpeg";
        }
    }

    private static Color ToColor(Vector3 colorVector)
    {
        return Color.FromArgb(
            255,
            Math.Clamp((int)Math.Round(colorVector.X * 255.0f, MidpointRounding.AwayFromZero), 0, 255),
            Math.Clamp((int)Math.Round(colorVector.Y * 255.0f, MidpointRounding.AwayFromZero), 0, 255),
            Math.Clamp((int)Math.Round(colorVector.Z * 255.0f, MidpointRounding.AwayFromZero), 0, 255));
    }

    private string? ResolveShapeModelPath(UIShape shape)
    {
        string? resolvedPath = ResolveAssetPath(
            shape.ModelAsset.ResolvedFileName,
            shape.ModelAsset.FixedFileName,
            shape.FixedFileName);
        if (string.IsNullOrWhiteSpace(resolvedPath) && _assetResolutionContext is not null)
        {
            resolvedPath = ResolveAssetPath(
                shape.ResolveModelAssetPath(_assetResolutionContext),
                shape.ModelAsset.FixedFileName,
                shape.FixedFileName);
        }

        return resolvedPath;
    }

    // Resolving a model's candidate files walks every configured extension, lists the game's folder and
    // scans every child folder of models/ -- 40+ ms per call with obj/3ds/w3d enabled. It ran on every
    // frame, so models.skn spent most of each frame on the filesystem (~20fps). The ordered candidate list
    // only changes when the selection changes, so it is cached per game; a short expiry still picks up
    // model files that are added or renamed while the frontend runs.
    private const long ModelCandidateCacheMilliseconds = 5000;
    private readonly Dictionary<string, (long ExpiresTicks, List<string> Candidates)> _modelCandidateCache = new(StringComparer.OrdinalIgnoreCase);

    // Finds and decodes a shape's model. With UseMultipleCores off this all happens here, on the render thread;
    // with it on, see TryLoadShapeModelInBackground. pending is true when the model is not ready yet.
    private bool TryLoadShapeModel(UIShape shape, out string resolvedModelPath, out ModelMesh mesh, out bool pending)
    {
        pending = false;
        if (_useMultipleCores)
        {
            return TryLoadShapeModelInBackground(shape, out resolvedModelPath, out mesh, out pending);
        }

        resolvedModelPath = string.Empty;
        mesh = ModelMesh.Empty;
        long now = Environment.TickCount64;
        string cacheKey = BuildModelCandidateCacheKey(shape);
        if (!_modelCandidateCache.TryGetValue(cacheKey, out (long ExpiresTicks, List<string> Candidates) cached) ||
            now >= cached.ExpiresTicks)
        {
            cached = (now + ModelCandidateCacheMilliseconds, ResolveShapeModelCandidates(shape));
            _modelCandidateCache[cacheKey] = cached;
        }

        foreach (string candidate in cached.Candidates)
        {
            if (ModelMeshLoader.TryLoad(candidate, out mesh))
            {
                resolvedModelPath = candidate;
                return true;
            }

            if (_debugModels > 0 && _loggedModelPaths.Add("failed:" + candidate))
            {
                _logInfo($"Model load rejected: {candidate}");
            }
        }

        return false;
    }

    // UseMultipleCores: finding a model's files (a scan of the models folders, tens of milliseconds) and decoding
    // the chosen file both run on thread-pool threads, so changing games never stalls a frame. Until a model is
    // ready the shape draws nothing. A candidate list that expires keeps being used while it is refreshed. The
    // models of the games next to the selection are found and decoded ahead of time (PrefetchNeighborModels).
    private sealed class ModelCandidateLookup
    {
        public long ExpiresTicks;
        public Task<List<string>> Current = Task.FromResult(new List<string>());
        public List<string>? Previous;
    }

    private const int ModelPrefetchDistance = 2;
    private readonly Dictionary<string, ModelCandidateLookup> _modelCandidateLookups = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _prefetchedModelGames = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _modelPrefetchSelections = new(StringComparer.OrdinalIgnoreCase);

    private bool TryLoadShapeModelInBackground(UIShape shape, out string resolvedModelPath, out ModelMesh mesh, out bool pending)
    {
        resolvedModelPath = string.Empty;
        mesh = ModelMesh.Empty;
        pending = false;
        PrefetchNeighborModels(shape);

        long now = Environment.TickCount64;
        string cacheKey = BuildModelCandidateCacheKey(shape);
        if (!_modelCandidateLookups.TryGetValue(cacheKey, out ModelCandidateLookup? lookup))
        {
            lookup = new ModelCandidateLookup
            {
                ExpiresTicks = now + ModelCandidateCacheMilliseconds,
                Current = StartModelCandidateLookup(shape)
            };
            _modelCandidateLookups[cacheKey] = lookup;
        }
        else if (now >= lookup.ExpiresTicks && lookup.Current.IsCompleted)
        {
            lookup.Previous = lookup.Current.Result;
            lookup.Current = StartModelCandidateLookup(shape);
            lookup.ExpiresTicks = now + ModelCandidateCacheMilliseconds;
        }

        List<string>? candidates = lookup.Current.IsCompletedSuccessfully ? lookup.Current.Result : lookup.Previous;
        if (candidates is null)
        {
            pending = !lookup.Current.IsCompleted;
            return false;
        }

        foreach (string candidate in candidates)
        {
            switch (ModelMeshLoader.TryGetOrStartLoad(candidate, out mesh))
            {
                case ModelMeshLoadState.Loaded:
                    resolvedModelPath = candidate;
                    return true;
                case ModelMeshLoadState.Pending:
                    // Candidates are tried in order, so a later one must not be shown while this one decodes.
                    pending = true;
                    mesh = ModelMesh.Empty;
                    return false;
                default:
                    if (_debugModels > 0 && _loggedModelPaths.Add("failed:" + candidate))
                    {
                        _logInfo($"Model load rejected: {candidate}");
                    }

                    break;
            }
        }

        mesh = ModelMesh.Empty;
        return false;
    }

    // Starts finding a shape's model files on a thread-pool thread. Everything that reads the game list or the
    // selection is resolved here first, so the task touches only strings and a private copy of the paths.
    private Task<List<string>> StartModelCandidateLookup(UIShape shape)
    {
        string? namedPath = ResolveAssetPath(
            shape.ModelAsset.ResolvedFileName,
            shape.ModelAsset.FixedFileName,
            shape.FixedFileName);
        UiAssetResolutionContext? context = _assetResolutionContext;
        if (context is null)
        {
            return Task.FromResult(string.IsNullOrWhiteSpace(namedPath) ? new List<string>() : new List<string> { namedPath });
        }

        return StartModelCandidateLookup(
            namedPath,
            UiAssetResolver.GetShapeModelFixedFileName(shape),
            UiAssetResolver.GetShapeModelSourceLabel(shape),
            CopyModelPathSettings(context),
            UiAssetResolver.ResolveSelectedRomName(shape, context),
            UiAssetResolver.ResolveCloneOf(shape, context),
            UiAssetResolver.ResolveCloneNames(shape, context).ToArray());
    }

    private static Task<List<string>> StartModelCandidateLookup(
        string? namedPath,
        string fixedFileName,
        string sourceLabel,
        UiAssetResolutionContext pathSettings,
        string romName,
        string cloneOf,
        IReadOnlyList<string> cloneNames)
    {
        return Task.Run(() =>
        {
            List<string> candidates = new();
            HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(namedPath) && seen.Add(namedPath))
            {
                candidates.Add(namedPath);
            }

            foreach (string candidate in UiAssetResolver.ResolveModelPathsForGame(
                         fixedFileName, sourceLabel, pathSettings, romName, cloneOf, cloneNames))
            {
                if (seen.Add(candidate))
                {
                    candidates.Add(candidate);
                }
            }

            return candidates;
        });
    }

    private static UiAssetResolutionContext CopyModelPathSettings(UiAssetResolutionContext context)
        => new UiAssetResolutionContext
        {
            AppRoot = context.AppRoot,
            DefaultModelsPath = context.DefaultModelsPath,
            ModelExtensions = context.ModelExtensions.ToArray(),
            ModelExtensionOrder = context.ModelExtensionOrder
        };

    // When the selection changes, finds and decodes (on thread-pool threads) the models of the games up to
    // ModelPrefetchDistance places above and below it, so they are usually ready by the time they are shown.
    // Each game is prefetched once per run. Only the game's own name and its parent's name are tried here: the
    // other clones of its family are known only for the selected game, so a model named after one of them is
    // found when that game is selected.
    private void PrefetchNeighborModels(UIShape shape)
    {
        UiAssetResolutionContext? context = _assetResolutionContext;
        if (context is null || context.Games.Items.Count < 2)
        {
            return;
        }

        string selection = context.SelectedRomName + "|" + shape.ListOffset.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (_modelPrefetchSelections.TryGetValue(shape.Name, out string? previousSelection) &&
            string.Equals(selection, previousSelection, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _modelPrefetchSelections[shape.Name] = selection;
        UiAssetResolutionContext pathSettings = CopyModelPathSettings(context);
        string fixedFileName = UiAssetResolver.GetShapeModelFixedFileName(shape);
        string sourceLabel = UiAssetResolver.GetShapeModelSourceLabel(shape);
        for (int distance = 1; distance <= ModelPrefetchDistance; distance++)
        {
            foreach (int offset in new[] { shape.ListOffset + distance, shape.ListOffset - distance })
            {
                GameEntry? game = context.Games.FindByListoffset(offset);
                if (game is null ||
                    string.IsNullOrWhiteSpace(game.GameName) ||
                    !_prefetchedModelGames.Add(shape.Name + "|" + game.GameName))
                {
                    continue;
                }

                Task<List<string>> lookup = StartModelCandidateLookup(
                    null, fixedFileName, sourceLabel, pathSettings, game.GameName, game.CloneOf ?? string.Empty, Array.Empty<string>());
                _ = lookup.ContinueWith(async completed =>
                {
                    if (!completed.IsCompletedSuccessfully)
                    {
                        return;
                    }

                    // The first candidate that decodes is the one that will be shown; its textures follow.
                    foreach (string candidate in completed.Result)
                    {
                        if (await ModelMeshLoader.LoadAsync(candidate).ConfigureAwait(false))
                        {
                            if (ModelMeshLoader.TryGetOrStartLoad(candidate, out ModelMesh prefetchedMesh) == ModelMeshLoadState.Loaded)
                            {
                                PrefetchModelTextures(candidate, prefetchedMesh);
                            }

                            return;
                        }
                    }
                }, TaskScheduler.Default);
            }
        }
    }

    private string BuildModelCandidateCacheKey(UIShape shape)
    {
        string selectedRom = _assetResolutionContext is null
            ? string.Empty
            : UiAssetResolver.ResolveSelectedRomName(shape, _assetResolutionContext);
        return string.Join(
            '|',
            shape.Name,
            selectedRom,
            _assetResolutionContext is null ? string.Empty : UiAssetResolver.ResolveCloneOf(shape, _assetResolutionContext),
            _assetResolutionContext is null ? string.Empty : string.Join(',', UiAssetResolver.ResolveCloneNames(shape, _assetResolutionContext)),
            shape.ModelAsset.FixedFileName,
            shape.FixedFileName,
            _assetResolutionContext?.ModelExtensionOrder ?? string.Empty,
            _assetResolutionContext?.DefaultModelsPath ?? string.Empty);
    }

    private List<string> ResolveShapeModelCandidates(UIShape shape)
    {
        List<string> candidates = new();
        HashSet<string> seenCandidates = new(StringComparer.OrdinalIgnoreCase);

        string? initiallyResolvedPath = ResolveShapeModelPath(shape);
        if (!string.IsNullOrWhiteSpace(initiallyResolvedPath))
        {
            if (seenCandidates.Add(initiallyResolvedPath))
            {
                candidates.Add(initiallyResolvedPath);
            }
        }

        if (_assetResolutionContext is not null)
        {
            foreach (string candidate in UiAssetResolver.ResolveShapeModelPaths(shape, _assetResolutionContext))
            {
                if (seenCandidates.Add(candidate))
                {
                    candidates.Add(candidate);
                }
            }
        }

        return candidates;
    }

}
