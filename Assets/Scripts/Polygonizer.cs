using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System;


[ExecuteInEditMode]
public class Polygonizer : MonoBehaviour
{
    public enum ImplicitModel
    {
        Mike,
        Elephant,
        Cables,
        Terrain,
        Sphere, 
        Box, 
        Cone
    }

    public enum MarchingMethod
    {
        MarchingCubes,
        MarchingTetrahedrons,
        MarchingSimplex,
    }

    const int threadGroupSize = 8;

    [Header("Model")]
    public ImplicitModel model = ImplicitModel.Mike;
    public Vector3 implicitCenter = new Vector3(0.0f, 0.0f, 0.0f);
    [Range(0.01f, 2.0f)] public float implicitScale = 1.0f;
    public bool animateImplicit = false;

    [Header("Parameters")]
    public MarchingMethod method = MarchingMethod.MarchingCubes;
    public Vector3Int dimensions = new Vector3Int(10, 10, 10);
    public bool lockDimensions = true;
    [Range(-0.1f, 0.1f)] public float isoLevel = 0.0f;

    [Header("Debug UI")]
    public bool showVoxelGrid = false;
    public bool showTetrahedronsGrid = false;
    public bool showSimplexGrid = false;
    [Range(0.0f, 1.0f)] public float debugTetrahedronsShift = 0.0f;

    [Header("References")]
    [SerializeField] private MeshFilter meshFilter = null;
    [SerializeField] private BoxCollider boundsCollider = null;
    [SerializeField] private ComputeShader marchingCubesShader = null;
    [SerializeField] private ComputeShader marchingTetrahedronsShader = null;
    [SerializeField] private ComputeShader marchingSimplexShader = null;
    [SerializeField] private ComputeShader pointsGeneratorShader = null;

    private Mesh mesh = null;
    private List<Vector3> verticesList = null;
    private List<int> trianglesList = null;

    private ComputeBuffer pointsBuffer = null;
    private ComputeBuffer secondaryPointsBuffer = null;
    private ComputeBuffer triangleBuffer = null;
    private ComputeBuffer triCountBuffer = null;

    private bool settingsUpdated = false;
    private float implicitTime = 0.0f;

    private Vector3 prevBoundsColliderCenter = Vector3.zero;
    private Vector3 prevBoundsColliderSize = Vector3.one;

    private void Awake()
    {
        if (mesh == null) mesh = new Mesh();
        meshFilter.mesh = mesh;

        verticesList = new List<Vector3>(GetNumVoxels() * 5);
        trianglesList = new List<int>(GetNumVoxels() * 5 * 3);
    }

    private void OnEnable()
    {
        EditorApplication.update += EditorUpdate;
    }

    private void OnDisable()
    {
        EditorApplication.update -= EditorUpdate;
    }

    private void EditorUpdate()
    {
        if (animateImplicit)
        {
            Update();
        }
    }

    private void Update()
    {
        if(animateImplicit)
        {
            implicitTime = Time.time;
            settingsUpdated = true;
        }
        else
        {
            implicitTime = 0.0f;
        }

        if (prevBoundsColliderCenter != boundsCollider.center || prevBoundsColliderSize != boundsCollider.size)
        {
            settingsUpdated = true;
        }

        if (Application.isPlaying || (settingsUpdated && CheckSettingsValid()))
        {
            Run();
            settingsUpdated = false;
        }

        prevBoundsColliderCenter = boundsCollider.center;
        prevBoundsColliderSize = boundsCollider.size;
    }

    private void OnDestroy()
    {
        if (Application.isPlaying) ReleaseBuffers();
    }

    private void OnValidate()
    {
        settingsUpdated = true;
    }

    public void Run()
    {
        CreateBuffers();

        UpdateMesh();

        if (!Application.isPlaying) ReleaseBuffers();
    }

    private void UpdateMesh()
    {
        // Dispatch points generation
        Vector3Int pointsDimensions = GetPointsDimensions();
        Vector3Int pointsNumThreadPerAxis = GetNumThreadsPerAxis(pointsDimensions);

        pointsGeneratorShader.SetBuffer(0, "pointsBuffer", pointsBuffer);
        pointsGeneratorShader.SetBuffer(0, "secondaryPointsBuffer", secondaryPointsBuffer);

        pointsGeneratorShader.SetInt("model", (int)model);
        pointsGeneratorShader.SetInt("method", (int)method);
        pointsGeneratorShader.SetInts("pointsDimensions", pointsDimensions.x, pointsDimensions.y, pointsDimensions.z);

        pointsGeneratorShader.SetVector("boundsCenter", GetBoundsCenter());
        pointsGeneratorShader.SetVector("boundsSize", GetBoundsSize());

        pointsGeneratorShader.SetVector("centre", implicitCenter);
        pointsGeneratorShader.SetFloat("scale", implicitScale);
        pointsGeneratorShader.SetFloat("time", implicitTime);

        pointsGeneratorShader.Dispatch(0, pointsNumThreadPerAxis.x, pointsNumThreadPerAxis.y, pointsNumThreadPerAxis.z);

        triangleBuffer.SetCounterValue(0);

        if (method == MarchingMethod.MarchingCubes)
        {
            Vector3Int voxelDimensions = GetVoxelDimensions();
            Vector3Int voxelNumThreadPerAxis = GetNumThreadsPerAxis(voxelDimensions);

            marchingCubesShader.SetBuffer(0, "triangleBuffer", triangleBuffer);
            marchingCubesShader.SetBuffer(0, "pointsBuffer", pointsBuffer);

            marchingCubesShader.SetInts("voxelDimensions", voxelDimensions.x, voxelDimensions.y, voxelDimensions.z);
            marchingCubesShader.SetInts("pointsDimensions", pointsDimensions.x, pointsDimensions.y, pointsDimensions.z);
            marchingCubesShader.SetFloat("isoLevel", isoLevel);

            marchingCubesShader.Dispatch(0, voxelNumThreadPerAxis.x, voxelNumThreadPerAxis.y, voxelNumThreadPerAxis.z);
        }
        else if (method == MarchingMethod.MarchingTetrahedrons)
        {
            Vector3Int voxelDimensions = GetVoxelDimensions();
            Vector3Int dispatchDimensions = new Vector3Int(voxelDimensions.x, voxelDimensions.y, 6 * voxelDimensions.z);
            Vector3Int numThreadPerAxis = GetNumThreadsPerAxis(dispatchDimensions);

            marchingTetrahedronsShader.SetBuffer(0, "triangleBuffer", triangleBuffer);
            marchingTetrahedronsShader.SetBuffer(0, "pointsBuffer", pointsBuffer);

            marchingTetrahedronsShader.SetInts("voxelDimensions", voxelDimensions.x, voxelDimensions.y, voxelDimensions.z);
            marchingTetrahedronsShader.SetInts("pointsDimensions", pointsDimensions.x, pointsDimensions.y, pointsDimensions.z);
            marchingTetrahedronsShader.SetFloat("isoLevel", isoLevel);

            marchingTetrahedronsShader.Dispatch(0, numThreadPerAxis.x, numThreadPerAxis.y, numThreadPerAxis.z);
        }
        else
        {
            Vector3Int voxelDimensions = GetVoxelDimensions();
            Vector3Int dispatchDimensions = new Vector3Int(voxelDimensions.x, voxelDimensions.y, 12 * voxelDimensions.z);
            Vector3Int numThreadPerAxis = GetNumThreadsPerAxis(dispatchDimensions);

            marchingSimplexShader.SetBuffer(0, "triangleBuffer", triangleBuffer);
            marchingSimplexShader.SetBuffer(0, "pointsBuffer", pointsBuffer);
            marchingSimplexShader.SetBuffer(0, "secondaryPointsBuffer", secondaryPointsBuffer);

            marchingSimplexShader.SetInts("voxelDimensions", voxelDimensions.x, voxelDimensions.y, voxelDimensions.z);
            marchingSimplexShader.SetInts("pointsDimensions", pointsDimensions.x, pointsDimensions.y, pointsDimensions.z);
            marchingSimplexShader.SetFloat("isoLevel", isoLevel);

            marchingSimplexShader.Dispatch(0, numThreadPerAxis.x, numThreadPerAxis.y, numThreadPerAxis.z);
        }

        // Get triangles count
        ComputeBuffer.CopyCount(triangleBuffer, triCountBuffer, 0);
        int[] triCountArray = { 0 };
        triCountBuffer.GetData(triCountArray);
        int numTriangles = triCountArray[0];

        // Get triangles data
        Triangle[] trianglesData = new Triangle[numTriangles];
        triangleBuffer.GetData(trianglesData);

        // Populate mesh
        mesh.Clear();
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        verticesList.Clear();
        trianglesList.Clear();

        for (int i = 0; i < numTriangles; i++)
        {
            verticesList.Add(trianglesData[i].a);
            verticesList.Add(trianglesData[i].b);
            verticesList.Add(trianglesData[i].c);

            trianglesList.Add(3 * i + 0);
            trianglesList.Add(3 * i + 1);
            trianglesList.Add(3 * i + 2);
        }

        mesh.SetVertices(verticesList);
        mesh.SetTriangles(trianglesList, 0);
        mesh.RecalculateNormals();
    }

    private bool CheckSettingsValid()
    {
        dimensions = Vector3Int.Min(Vector3Int.Max(dimensions, new Vector3Int(3, 3, 3)), new Vector3Int(125, 125, 125));

        if(lockDimensions)
        {
            dimensions.y = dimensions.x;
            dimensions.z = dimensions.x;
        }

        return true;
    }

    private Vector3 GetBoundsCenter() { return boundsCollider.bounds.center; }
    private Vector3 GetBoundsSize() { return boundsCollider.bounds.size; }

    private Vector3Int GetVoxelDimensions() { return dimensions; }
    private Vector3Int GetPointsDimensions() { return new Vector3Int(dimensions.x + 1, dimensions.y + 1, dimensions.z + 1); }

    private int GetNumVoxels() { return dimensions.x * dimensions.y * dimensions.z; }
    private int GetNumPoints() { return (dimensions.x + 1) * (dimensions.y + 1) * (dimensions.z + 1); }
    private Vector3Int GetNumThreadsPerAxis(Vector3Int size)
    {
        return new Vector3Int(
            Mathf.CeilToInt(size.x / (float)threadGroupSize),
            Mathf.CeilToInt(size.y / (float)threadGroupSize),
            Mathf.CeilToInt(size.z / (float)threadGroupSize));
    }

    private void CreateBuffers()
    {
        int numVoxels = GetNumVoxels();
        int numPoints = GetNumPoints();
        int maxTriangleCount = 5 * numVoxels;
        if (method == MarchingMethod.MarchingTetrahedrons) maxTriangleCount = 6 * 2 * numVoxels;
        if (method == MarchingMethod.MarchingSimplex) maxTriangleCount = 12 * 2 * numVoxels;

        if (!Application.isPlaying || 
            (pointsBuffer == null || pointsBuffer.count != numPoints ||
             secondaryPointsBuffer == null || secondaryPointsBuffer.count != numPoints||
             triangleBuffer.count != maxTriangleCount))
        {
            if (Application.isPlaying) ReleaseBuffers();

            pointsBuffer = new ComputeBuffer(numPoints, sizeof(float) * 4);
            secondaryPointsBuffer = new ComputeBuffer(numPoints, sizeof(float) * 4);
            triangleBuffer = new ComputeBuffer(maxTriangleCount, sizeof(float) * 3 * 3, ComputeBufferType.Append);
            triCountBuffer = new ComputeBuffer(1, sizeof(int), ComputeBufferType.Raw);
        }
    }

    private void ReleaseBuffers()
    {
        if (pointsBuffer != null) pointsBuffer.Release();
        if (secondaryPointsBuffer != null) secondaryPointsBuffer.Release();
        if (triangleBuffer != null) triangleBuffer.Release();
        if (triCountBuffer != null) triCountBuffer.Release();
    }

    private Vector3 GridToWorld(Vector3 coords, Vector3Int dim, Vector3 center, Vector3 size)
    {
        return GetBoundsCenter() + Vector3.Scale(new Vector3(
                            coords.x / dimensions.x - 0.5f,
                            coords.y / dimensions.y - 0.5f,
                            coords.z / dimensions.z - 0.5f), GetBoundsSize());
    }

    private void SetDebugColor(Color color)
    {
        Handles.color = color;
        Gizmos.color = color;
    }

    private void DrawDebugTetrahedron(Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3)
    {

        Vector3 barycenter = (v0 + v1 + v2 + v3) / 4.0f;
        float t = debugTetrahedronsShift;
        v0 = Vector3.Lerp(v0, barycenter, t);
        v1 = Vector3.Lerp(v1, barycenter, t);
        v2 = Vector3.Lerp(v2, barycenter, t);
        v3 = Vector3.Lerp(v3, barycenter, t);

        Gizmos.DrawLine(v0, v1);
        Gizmos.DrawLine(v0, v2);
        Gizmos.DrawLine(v0, v3);
        Gizmos.DrawLine(v1, v2);
        Gizmos.DrawLine(v1, v3);
        Gizmos.DrawLine(v2, v3);
    }

    static Vector3Int[] tetrahedronsOffsets = new Vector3Int[]{
        new Vector3Int(0, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(1, 1, 0), new Vector3Int(1, 1, 1),
        new Vector3Int(0, 0, 0), new Vector3Int(1, 1, 0), new Vector3Int(1, 0, 0), new Vector3Int(1, 1, 1),
        new Vector3Int(0, 0, 0), new Vector3Int(1, 0, 0), new Vector3Int(1, 0, 1), new Vector3Int(1, 1, 1),
        new Vector3Int(0, 0, 0), new Vector3Int(1, 0, 1), new Vector3Int(0, 0, 1), new Vector3Int(1, 1, 1),
        new Vector3Int(0, 0, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 1, 1), new Vector3Int(1, 1, 1),
        new Vector3Int(0, 0, 0), new Vector3Int(0, 1, 1), new Vector3Int(0, 1, 0), new Vector3Int(1, 1, 1)
    };

    static int[] simplexOffsets = {
        // main grid            // secondary grid
        0, 0, 0,  0, 1, 0,      0, 0, 0,  -1, 0, 0,
        0, 0, 0,  0, 1, 0,      0, 0,-1,  -1,0, -1,
        0, 0, 0,  0, 0, 1,      0, 0, 0,  -1, 0, 0,
        0, 0, 0,  0, 0, 1,      0,-1, 0,  -1,-1, 0,
    };

    private void DrawDebugDisphenoidalTetrahedornQuatuor(Vector3Int coords, int axis)
    {        
        for(int i = 0; i < 4; i++)
        {
            Vector3Int i0 = coords + new Vector3Int(simplexOffsets[12 * i + ((axis + 0) % 3)],     simplexOffsets[12 * i + ((axis + 1) % 3)],     simplexOffsets[12 * i + ((axis + 2) % 3)]);
            Vector3Int i1 = coords + new Vector3Int(simplexOffsets[12 * i + 3 + ((axis + 0) % 3)], simplexOffsets[12 * i + 3 + ((axis + 1) % 3)], simplexOffsets[12 * i + 3 + ((axis + 2) % 3)]);
            Vector3Int i2 = coords + new Vector3Int(simplexOffsets[12 * i + 6 + ((axis + 0) % 3)], simplexOffsets[12 * i + 6 + ((axis + 1) % 3)], simplexOffsets[12 * i + 6 + ((axis + 2) % 3)]);
            Vector3Int i3 = coords + new Vector3Int(simplexOffsets[12 * i + 9 + ((axis + 0) % 3)], simplexOffsets[12 * i + 9 + ((axis + 1) % 3)], simplexOffsets[12 * i + 9 + ((axis + 2) % 3)]);

            Vector3 v0 = GridToWorld(i0, GetPointsDimensions(), GetBoundsCenter(), GetBoundsSize());
            Vector3 v1 = GridToWorld(i1, GetPointsDimensions(), GetBoundsCenter(), GetBoundsSize());
            Vector3 v2 = GridToWorld(0.5f * Vector3.one + i2, GetPointsDimensions(), GetBoundsCenter(), GetBoundsSize());
            Vector3 v3 = GridToWorld(0.5f * Vector3.one + i3, GetPointsDimensions(), GetBoundsCenter(), GetBoundsSize());
        
            DrawDebugTetrahedron(v0, v1, v2, v3);
        }
    }


    private void OnDrawGizmos()
    {
        Vector3Int drawDimensions = Vector3Int.Min(dimensions, new Vector3Int(10, 10, 10)); // limits because it can crash

        if (showVoxelGrid)
        {
            for (int k = 0; k < drawDimensions.z; k++)
            {
                for (int j = 0; j < drawDimensions.y; j++)
                {
                    for (int i = 0; i < drawDimensions.x; i++)
                    {
                        Gizmos.color = new Color(0.2f, 0.8f, 0.2f);
                        Vector3 center = GridToWorld(new Vector3(0.5f + i, 0.5f + j, 0.5f + k), GetVoxelDimensions(), GetBoundsCenter(), GetBoundsSize());
                        Vector3 size = Vector3.Scale(new Vector3(1.0f / (dimensions.x), 1.0f / (dimensions.y), 1.0f / (dimensions.z)), GetBoundsSize());
                        Gizmos.DrawWireCube(center, size);
                    }
                }
            }
        }

        if (showTetrahedronsGrid)
        {
            Gizmos.color = new Color(0.8f, 0.2f, 0.2f);
            for (int k = 0; k < drawDimensions.z; k++)
            {
                for (int j = 0; j < drawDimensions.y; j++)
                {
                    for (int i = 0; i < drawDimensions.x; i++)
                    {
                        SetDebugColor(new Color(0.8f, 0.2f, 0.2f));

                        for (int l = 0; l < 6; l++)
                        {
                            Vector3 v0 = GridToWorld(new Vector3(i, j, k) + tetrahedronsOffsets[4 * l + 0], GetPointsDimensions(), GetBoundsCenter(), GetBoundsSize());
                            Vector3 v1 = GridToWorld(new Vector3(i, j, k) + tetrahedronsOffsets[4 * l + 1], GetPointsDimensions(), GetBoundsCenter(), GetBoundsSize());
                            Vector3 v2 = GridToWorld(new Vector3(i, j, k) + tetrahedronsOffsets[4 * l + 2], GetPointsDimensions(), GetBoundsCenter(), GetBoundsSize());
                            Vector3 v3 = GridToWorld(new Vector3(i, j, k) + tetrahedronsOffsets[4 * l + 3], GetPointsDimensions(), GetBoundsCenter(), GetBoundsSize());
                            DrawDebugTetrahedron(v0, v1, v2, v3);
                        }
                    }
                }
            }
        }

        if (showSimplexGrid)
        {
            Vector3Int dim = Vector3Int.Min(GetVoxelDimensions(), new Vector3Int(10, 10, 10));
            for (int k = 0; k < dim.z; k++)
            {
                for (int j = 0; j < dim.y; j++)
                {
                    for (int i = 0; i < dim.x; i++)
                    {
                        Vector3Int coords = new Vector3Int(i, j, k);

                        //float rad = 0.05f;
                        //SetDebugColor(new Color(0.2f, 0.2f, 0.8f));
                        //Gizmos.DrawSphere(GridToWorld(coords, GetPointsDimensions(), GetBoundsCenter(), GetBoundsSize()), rad);
                        //SetDebugColor(new Color(0.8f, 0.2f, 0.2f));
                        //Gizmos.DrawSphere(GridToWorld(coords - 0.5f * Vector3.one, GetPointsDimensions(), GetBoundsCenter(), GetBoundsSize()), rad);

                        SetDebugColor(new Color(0.2f, 0.2f, 0.8f));
                        
                        for(int axis = 0; axis < 3; axis++)
                            DrawDebugDisphenoidalTetrahedornQuatuor(coords, axis);
                    }
                }
            }
        }
    }

    struct Triangle
    {
        public Vector3 a;
        public Vector3 b;
        public Vector3 c;
    }
}
