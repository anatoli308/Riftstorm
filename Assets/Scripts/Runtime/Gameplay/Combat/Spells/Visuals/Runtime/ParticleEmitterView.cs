using System.Collections.Generic;
using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime
{
    /// <summary>
    /// Draws one running <see cref="ParticleSimulation"/> as a mesh of textured quads. The emitter
    /// follows an anchor transform (a unit or a kit playback); when the anchor disappears the
    /// emission ends. Instances are pooled: a finished emitter parks itself and is reused by the
    /// next <see cref="Rent"/>.
    /// </summary>
    /// <remarks>
    /// The object is never a child of the anchor, so scale, flips and the destruction of the
    /// anchor do not touch live particles. Per frame nothing is allocated: the vertex arrays are
    /// kept and only grow when a system needs more particles than any system before it.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class ParticleEmitterView : MonoBehaviour
    {
        private const int k_VerticesPerQuad = 4;
        private const int k_IndicesPerQuad = 6;
        private const string k_PoolRootName = "ParticleEmitters";

        private static readonly Stack<ParticleEmitterView> s_Pool = new();
        private static int[] s_Triangles = new int[0];
        private static Transform s_PoolRoot;
        private static int s_NextSeed = 1;

        private ParticleSimulation m_Simulation;
        private Mesh m_Mesh;
        private MeshRenderer m_Renderer;
        private Vector3[] m_Vertices = new Vector3[0];
        private Color32[] m_Colors = new Color32[0];
        private Vector2[] m_Uvs = new Vector2[0];
        private Rect m_TileUv;
        private Transform m_Anchor;
        private Vector2 m_Offset;
        private float m_MaxEmitSeconds;
        private int m_Generation;
        private bool m_FollowAnchor;
        private bool m_Running;

        /// <summary>Counts up each time the instance is rented; a handle of an earlier use no longer matches.</summary>
        internal int Generation => m_Generation;

        /// <summary>True from <see cref="Rent"/> until the last particle is gone.</summary>
        internal bool IsRunning => m_Running;

        /// <summary>True while new particles are created.</summary>
        internal bool IsEmitting => m_Running && m_Simulation.IsEmitting;

        /// <summary>Emitters that are running right now (for leak checks).</summary>
        public static int RunningCount { get; private set; }

        /// <summary>Parked emitters waiting for reuse (for leak checks).</summary>
        public static int PooledCount => s_Pool.Count;

        /// <summary>Live particles of this emitter.</summary>
        public int ParticleCount => m_Running ? m_Simulation.Count : 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_Pool.Clear();
            s_PoolRoot = null;
            RunningCount = 0;
        }

        /// <summary>Takes an emitter from the pool (or creates one) and starts it.</summary>
        /// <param name="definition">Definition of the system.</param>
        /// <param name="anchor">Transform the emitter follows.</param>
        /// <param name="offset">Offset of the emitter from the anchor in world units.</param>
        /// <param name="options">How the emitter is attached and drawn.</param>
        /// <param name="material">Shared material with the atlas texture.</param>
        internal static ParticleEmitterView Rent(
            ParticleSystemDefinition definition,
            Transform anchor,
            Vector2 offset,
            in ParticleEmitterOptions options,
            Material material)
        {
            ParticleEmitterView view = null;
            while (view == null && s_Pool.Count > 0)
            {
                view = s_Pool.Pop();
            }
            if (view == null)
            {
                view = Create();
            }
            view.Begin(definition, anchor, offset, options, material);
            return view;
        }

        /// <summary>Ends emission; live particles finish their life, then the emitter parks itself.</summary>
        internal void StopEmitting()
        {
            if (m_Running)
            {
                m_Simulation.Stop();
            }
        }

        /// <summary>Continues emission of an emitter that is still fading out.</summary>
        internal void ResumeEmitting()
        {
            if (m_Running && m_Anchor != null)
            {
                m_Simulation.Resume();
            }
        }

        /// <summary>Removes all particles at once and parks the emitter.</summary>
        internal void Release()
        {
            if (!m_Running)
            {
                return;
            }
            m_Running = false;
            m_Anchor = null;
            m_Simulation.Clear();
            m_Mesh.Clear(keepVertexLayout: true);
            gameObject.SetActive(false);
            RunningCount--;
            s_Pool.Push(this);
        }

        private static ParticleEmitterView Create()
        {
            if (s_PoolRoot == null)
            {
                s_PoolRoot = new GameObject(k_PoolRootName).transform;
            }
            GameObject go = new("ParticleEmitter");
            go.transform.SetParent(s_PoolRoot, worldPositionStays: false);
            ParticleEmitterView view = go.AddComponent<ParticleEmitterView>();
            view.m_Simulation = new ParticleSimulation(s_NextSeed++);
            view.m_Mesh = new Mesh { name = "ParticleEmitterMesh" };
            view.m_Mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = view.m_Mesh;
            view.m_Renderer = go.AddComponent<MeshRenderer>();
            view.m_Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            view.m_Renderer.receiveShadows = false;
            return view;
        }

        private void Begin(
            ParticleSystemDefinition definition,
            Transform anchor,
            Vector2 offset,
            in ParticleEmitterOptions options,
            Material material)
        {
            m_Generation++;
            m_Anchor = anchor;
            m_Offset = offset;
            m_FollowAnchor = options.MoveParticlesWithAnchor;
            m_MaxEmitSeconds = options.MaxEmitSeconds;
            m_Running = true;
            RunningCount++;

            // Das Raster hat immer vier Spalten; die Aufloesung der Textur (Ersatz-Atlas) ist frei.
            Texture atlas = material != null ? material.mainTexture : null;
            int columns = CasterParticleSpawner.AtlasColumns;
            int rows = atlas != null && atlas.width > 0
                ? Mathf.Max(1, atlas.height * columns / atlas.width)
                : CasterParticleSpawner.AtlasRows;
            m_TileUv = ParticleUnits.TileUv(definition.TileX, definition.TileY, columns, rows);
            FillUvs();

            m_Renderer.sharedMaterial = material;
            m_Renderer.sortingOrder = options.SortingOrder;
            transform.SetPositionAndRotation(anchor.position, Quaternion.identity);
            m_Simulation.Begin(definition, EmitterPosition());
            m_Mesh.Clear(keepVertexLayout: true);
            gameObject.SetActive(true);
        }

        private void LateUpdate()
        {
            if (!m_Running)
            {
                return;
            }
            if (!TrackAnchor())
            {
                return;
            }
            m_Simulation.Step(Time.deltaTime);
            if (m_MaxEmitSeconds > 0f && m_Simulation.Age >= m_MaxEmitSeconds)
            {
                m_Simulation.Stop();
            }
            if (m_Simulation.IsFinished)
            {
                Release();
                return;
            }
            RebuildMesh();
        }

        /// <summary>
        /// Moves the emitter with its anchor. Without an anchor the emission ends; particles that
        /// move with their unit vanish with it. False when the emitter was released.
        /// </summary>
        private bool TrackAnchor()
        {
            if (m_Anchor != null && m_Anchor.gameObject.activeInHierarchy)
            {
                transform.position = m_Anchor.position;
                m_Simulation.MoveEmitter(EmitterPosition(), m_FollowAnchor);
                return true;
            }
            m_Anchor = null;
            if (m_FollowAnchor)
            {
                Release();
                return false;
            }
            m_Simulation.Stop();
            return true;
        }

        private Vector2 EmitterPosition()
        {
            Vector3 anchor = m_Anchor.position;
            return new Vector2(anchor.x + m_Offset.x, anchor.y + m_Offset.y);
        }

        private void RebuildMesh()
        {
            int count = m_Simulation.Count;
            EnsureBuffers(count);
            Vector3 origin = transform.position;
            float extent = 0f;
            for (int i = 0; i < count; i++)
            {
                ref readonly ParticleSimulation.Particle particle = ref m_Simulation[i];
                float half = Mathf.Max(0f, particle.Size) * 0.5f;
                float x = particle.Position.x - origin.x;
                float y = particle.Position.y - origin.y;
                int v = i * k_VerticesPerQuad;
                m_Vertices[v] = new Vector3(x - half, y - half, 0f);
                m_Vertices[v + 1] = new Vector3(x - half, y + half, 0f);
                m_Vertices[v + 2] = new Vector3(x + half, y + half, 0f);
                m_Vertices[v + 3] = new Vector3(x + half, y - half, 0f);
                Color32 color = ParticleUnits.ToColor32(particle.Color);
                m_Colors[v] = color;
                m_Colors[v + 1] = color;
                m_Colors[v + 2] = color;
                m_Colors[v + 3] = color;
                extent = Mathf.Max(extent, Mathf.Abs(x) + half, Mathf.Abs(y) + half);
            }

            int vertexCount = count * k_VerticesPerQuad;
            m_Mesh.Clear(keepVertexLayout: true);
            m_Mesh.SetVertices(m_Vertices, 0, vertexCount);
            m_Mesh.SetColors(m_Colors, 0, vertexCount);
            m_Mesh.SetUVs(0, m_Uvs, 0, vertexCount);
            m_Mesh.SetTriangles(s_Triangles, 0, count * k_IndicesPerQuad, 0, calculateBounds: false);
            // Symmetrisch um den Anker: der Sortierpunkt des Renderers bleibt der Anker.
            m_Mesh.bounds = new Bounds(Vector3.zero, new Vector3(extent * 2f, extent * 2f, 0.1f));
        }

        private void EnsureBuffers(int particleCount)
        {
            int vertexCount = particleCount * k_VerticesPerQuad;
            if (m_Vertices.Length < vertexCount)
            {
                int capacity = Mathf.NextPowerOfTwo(vertexCount);
                m_Vertices = new Vector3[capacity];
                m_Colors = new Color32[capacity];
                m_Uvs = new Vector2[capacity];
                FillUvs();
            }
            EnsureTriangles(particleCount);
        }

        private void FillUvs()
        {
            for (int v = 0; v + 3 < m_Uvs.Length; v += k_VerticesPerQuad)
            {
                m_Uvs[v] = new Vector2(m_TileUv.xMin, m_TileUv.yMin);
                m_Uvs[v + 1] = new Vector2(m_TileUv.xMin, m_TileUv.yMax);
                m_Uvs[v + 2] = new Vector2(m_TileUv.xMax, m_TileUv.yMax);
                m_Uvs[v + 3] = new Vector2(m_TileUv.xMax, m_TileUv.yMin);
            }
        }

        private static void EnsureTriangles(int particleCount)
        {
            int needed = particleCount * k_IndicesPerQuad;
            if (s_Triangles.Length >= needed)
            {
                return;
            }
            int quads = Mathf.NextPowerOfTwo(particleCount);
            int[] triangles = new int[quads * k_IndicesPerQuad];
            for (int q = 0; q < quads; q++)
            {
                int v = q * k_VerticesPerQuad;
                int t = q * k_IndicesPerQuad;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
            }
            s_Triangles = triangles;
        }

        private void OnDestroy()
        {
            if (m_Running)
            {
                m_Running = false;
                RunningCount--;
            }
            if (m_Mesh != null)
            {
                Destroy(m_Mesh);
            }
        }
    }
}
