using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class MetaballTools
{
    const string ScenePath = "Assets/Scenes/MetaballLab.unity";

    [MenuItem("Metaball Lab/Create Demo Scene")]
    public static void CreateScene()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var camera=new GameObject("Demo Camera").AddComponent<Camera>();
        camera.clearFlags=CameraClearFlags.SolidColor;
        ColorUtility.TryParseHtmlString("#0A1320",out Color background);
        camera.backgroundColor=background;
        camera.orthographic=true;
        camera.orthographicSize=3.12f;
        camera.rect=new Rect(.286f,0,.714f,1);
        var demo=new GameObject("Metaball Lab").AddComponent<MetaballDemo>();
        demo.view=camera;
        demo.surfaceShader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/MetaballSurface.shader");
        if(demo.surfaceShader==null) throw new Exception("Surface shader missing.");
        PlayerSettings.productName="Metaball Lab";
        PlayerSettings.companyName="Metaball Lab";
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth=1280;
        PlayerSettings.defaultScreenHeight=720;
        PlayerSettings.resizableWindow=true;
        PlayerSettings.runInBackground=true;
        EditorSceneManager.SaveScene(scene,ScenePath);
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
        AssetDatabase.SaveAssets();
    }

    static int Root(int[] parent,int node)
    {
        while(parent[node]!=node)
        {
            parent[node]=parent[parent[node]];
            node=parent[node];
        }
        return node;
    }

    static int Components(Mesh mesh)
    {
        int[] parent=new int[mesh.vertexCount];
        for(int i=0;i<parent.Length;i++) parent[i]=i;
        var used=new HashSet<int>();
        int[] triangles=mesh.triangles;
        for(int i=0;i<triangles.Length;i+=3)
        {
            int a=triangles[i], b=triangles[i+1], c=triangles[i+2];
            parent[Root(parent,b)] = Root(parent,a);
            parent[Root(parent,c)] = Root(parent,a);
            used.Add(a); used.Add(b); used.Add(c);
        }
        var roots=new HashSet<int>();
        foreach(int vertex in used) roots.Add(Root(parent,vertex));
        return roots.Count;
    }

    public static void Verify()
    {
        var extractor=new IsoSurface(34,3.65f);
        var mesh=new Mesh();
        var pair=new[]
        {
            new FieldSource {center=new Vector3(-1.4f,0,0),radius=1.48f,color=Color.blue},
            new FieldSource {center=new Vector3(1.4f,0,0),radius=1.48f,color=Color.green},
        };
        try
        {
            extractor.Rebuild(mesh,pair,.32f,false);
            if(Components(mesh)!=2) throw new Exception("Expected separated surfaces.");
            pair[0].center.x=-.55f;
            pair[1].center.x=.55f;
            extractor.Rebuild(mesh,pair,.32f,false);
            if(Components(mesh)!=1) throw new Exception("Expected a merged surface.");
            float maximumY=GetMaxY(mesh);
            extractor.Rebuild(mesh,pair,.65f,false);
            if(!(GetMaxY(mesh)<maximumY)) throw new Exception("Higher threshold should shrink the surface.");
            extractor.Rebuild(mesh,pair,.65f,true);
            if(mesh.GetTopology(0)!=MeshTopology.Lines || mesh.GetIndexCount(0)==0)
                throw new Exception("Expected wireframe lines.");
            Debug.Log("METABALL_VERIFY_OK: separate=2 merged=1 threshold=shrink wire=lines");
        }
        finally { UnityEngine.Object.DestroyImmediate(mesh); }
    }

    static float GetMaxY(Mesh mesh)
    {
        float result=float.NegativeInfinity;
        foreach(var v in mesh.vertices) result=Mathf.Max(result,v.y);
        return result;
    }

    public static void BuildForRecording()
    {
        CreateScene();
        Verify();
        string target=Environment.GetEnvironmentVariable("METABALL_PLAYER");
        if(string.IsNullOrEmpty(target)) throw new Exception("METABALL_PLAYER is required.");
        var report=BuildPipeline.BuildPlayer(new[]{ScenePath},target,BuildTarget.StandaloneWindows64,BuildOptions.None);
        if(report.summary.result!=BuildResult.Succeeded) throw new Exception(report.summary.result.ToString());
        Debug.Log("METABALL_PLAYER_OK");
    }
}

