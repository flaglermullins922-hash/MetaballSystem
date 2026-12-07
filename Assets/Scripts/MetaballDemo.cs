using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(MeshFilter),typeof(MeshRenderer))]
public sealed class MetaballDemo : MonoBehaviour
{
    public Camera view;
    public Shader surfaceShader;
    const int Limit = 6;
    const float InitialIso = .32f;
    const float Boundary = 1.75f;
    static readonly Color[] Palette = {
        new Color(.05f,.73f,.75f), new Color(.28f,.36f,.95f),
        new Color(.96f,.54f,.25f), new Color(.72f,.37f,.86f),
        new Color(.42f,.84f,.65f), new Color(.97f,.47f,.56f)
    };

    readonly List<FieldSource> sources = new List<FieldSource>(Limit);
    IsoSurface extractor;
    Mesh mesh;
    Material material;
    float iso, nextMesh, yaw, pitch;
    bool playing, wire, markers, dirty;
    int dragged = -1;
    Plane dragPlane;
    Vector3 dragOffset, lastMouse;
    GUIStyle title, section, paragraph, metric, eyebrow;
    Texture2D panel, accent, rule;

    void Awake()
    {
        extractor = new IsoSurface(34,3.65f);
        mesh = new Mesh { name = "Dynamic isosurface" };
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;
        material = new Material(surfaceShader);
        GetComponent<MeshRenderer>().sharedMaterial = material;
        ResetDemo();
    }

    void ResetDemo()
    {
        sources.Clear();
        Add(new Vector3(-1.35f,.20f,0),new Vector3(.80f,-.17f,.04f),1.48f);
        Add(new Vector3(1.35f,-.20f,0),new Vector3(-.72f,.18f,-.08f),1.48f);
        iso=InitialIso;
        yaw=-9; pitch=10;
        dragged=-1;
        playing=true;
        wire=false;
        markers=false;
        dirty=true;
        UpdateCamera();
    }

    void Add(Vector3 center,Vector3 velocity,float radius)
    {
        sources.Add(new FieldSource {center=center,velocity=velocity,radius=radius,color=Palette[sources.Count]});
        dirty=true;
    }

    void AddSource()
    {
        if (sources.Count>=Limit) return;
        int n=sources.Count;
        float angle=n*2.39996f;
        Add(new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),.15f)*1.25f,
            new Vector3(-Mathf.Sin(angle)*.6f, Mathf.Cos(angle)*.6f, n%2==0?.23f:-.23f),1.28f);
    }

    void RemoveSource()
    {
        if (sources.Count<=1) return;
        if (dragged==sources.Count-1) dragged=-1;
        sources.RemoveAt(sources.Count-1);
        dirty=true;
    }

    void SetIso(float value)
    {
        value=Mathf.Clamp(value,.12f,.72f);
        if (Mathf.Approximately(iso,value)) return;
        iso=value;
        dirty=true;
    }

    void ToggleWire()
    {
        wire=!wire;
        dirty=true;
    }

    void UpdateCamera()
    {
        view.transform.position=Quaternion.Euler(pitch,yaw,0)*new Vector3(0,0,-8.3f);
        view.transform.LookAt(Vector3.zero);
    }

    void Pointer()
    {
        Vector3 mouse=Input.mousePosition;
        bool viewport=view.pixelRect.Contains(mouse);
        if (viewport && Input.GetMouseButtonDown(0))
        {
            float closest=88f*Screen.height/720f;
            for (int i=0;i<sources.Count;i++)
            {
                Vector3 projected=view.WorldToScreenPoint(sources[i].center);
                float distance=Vector2.Distance(mouse,projected);
                if (distance>=closest) continue;
                closest=distance;
                dragged=i;
            }
            if (dragged>=0)
            {
                Vector3 center=sources[dragged].center;
                dragPlane=new Plane(view.transform.forward,center);
                Ray ray=view.ScreenPointToRay(mouse);
                if (dragPlane.Raycast(ray,out float enter)) dragOffset=center-ray.GetPoint(enter);
            }
        }
        if (dragged>=0 && Input.GetMouseButton(0))
        {
            Ray ray=view.ScreenPointToRay(mouse);
            if (dragPlane.Raycast(ray,out float enter))
            {
                FieldSource source=sources[dragged];
                Vector3 point=ray.GetPoint(enter)+dragOffset;
                source.center=new Vector3(Mathf.Clamp(point.x,-Boundary,Boundary),
                    Mathf.Clamp(point.y,-1.30f,1.30f),Mathf.Clamp(point.z,-1.10f,1.10f));
                sources[dragged]=source;
                dirty=true;
            }
        }
        if (Input.GetMouseButtonUp(0)) dragged=-1;
        if (viewport && Input.GetMouseButton(1) && !Input.GetMouseButtonDown(1))
        {
            yaw+=(mouse.x-lastMouse.x)*.32f;
            pitch=Mathf.Clamp(pitch-(mouse.y-lastMouse.y)*.32f,-65f,65f);
            UpdateCamera();
        }
        lastMouse=mouse;
    }

    static void Advance(ref float position,ref float speed,float bound,float delta)
    {
        position+=speed*delta;
        if (position>bound) {position=2*bound-position; speed=-Mathf.Abs(speed);}
        if (position<-bound) {position=-2*bound-position; speed=Mathf.Abs(speed);}
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space)) AddSource();
        if (Input.GetKeyDown(KeyCode.Backspace)) RemoveSource();
        if (Input.GetKeyDown(KeyCode.LeftArrow)) SetIso(iso-.04f);
        if (Input.GetKeyDown(KeyCode.RightArrow)) SetIso(iso+.04f);
        if (Input.GetKeyDown(KeyCode.P)) playing=!playing;
        if (Input.GetKeyDown(KeyCode.W)) ToggleWire();
        if (Input.GetKeyDown(KeyCode.M)) markers=!markers;
        if (Input.GetKeyDown(KeyCode.R)) ResetDemo();
        Pointer();
        if (playing)
        {
            float delta=Mathf.Min(Time.deltaTime,.05f);
            for (int i=0;i<sources.Count;i++)
            {
                if (i==dragged) continue;
                FieldSource ball=sources[i];
                Advance(ref ball.center.x,ref ball.velocity.x,Boundary,delta);
                Advance(ref ball.center.y,ref ball.velocity.y,.72f,delta);
                Advance(ref ball.center.z,ref ball.velocity.z,.62f,delta);
                sources[i]=ball;
            }
            dirty=true;
        }
        if (dirty && Time.unscaledTime>=nextMesh)
        {
            extractor.Rebuild(mesh,sources,iso,wire);
            material.SetFloat("_Wire",wire?1:0);
            nextMesh=Time.unscaledTime+1f/30;
            dirty=false;
        }
    }

    static Texture2D Swatch(string html)
    {
        ColorUtility.TryParseHtmlString(html,out Color color);
        Texture2D t=new Texture2D(1,1);
        t.SetPixel(0,0,color);
        t.Apply();
        return t;
    }

    GUIStyle Label(int size,string html,bool bold=false)
    {
        ColorUtility.TryParseHtmlString(html,out Color color);
        GUIStyle style=new GUIStyle(GUI.skin.label) {fontSize=size,fontStyle=bold?FontStyle.Bold:FontStyle.Normal};
        style.normal.textColor=color;
        return style;
    }

    void InitGui()
    {
        if (title!=null) return;
        title=Label(38,"#F0F7FD",true);
        section=Label(15,"#A4BED4",true);
        paragraph=Label(15,"#ABC0D3");
        metric=Label(28,"#80EDDD",true);
        eyebrow=Label(14,"#78E1D5",true);
        panel=Swatch("#131F30");
        rule=Swatch("#273952");
        accent=Swatch("#78E1D5");
    }

    void OnGUI()
    {
        InitGui();
        float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
        float width=Screen.width/scale, height=Screen.height/scale;
        view.rect=new Rect(366f/width,0,1-366f/width,1);
        GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
        GUI.DrawTexture(new Rect(0,0,366,height),panel);
        GUI.DrawTexture(new Rect(365,0,1,height),rule);
        GUI.DrawTexture(new Rect(28,33,25,3),accent);
        GUI.Label(new Rect(27,48,310,30),"IMPLICIT SURFACES",eyebrow);
        GUI.Label(new Rect(24,77,324,60),"Metaball Lab",title);

        GUI.Label(new Rect(27,160,300,25),"ISOVALUE",section);
        GUI.Label(new Rect(25,183,150,44),iso.ToString("0.00"),metric);
        SetIso(GUI.HorizontalSlider(new Rect(29,237,300,18),iso,.12f,.72f));
        GUI.DrawTexture(new Rect(29,277,300,1),rule);
        GUI.Label(new Rect(27,293,310,28),$"SOURCES  {sources.Count} / {Limit}      TRIANGLES  {extractor.TriangleCount:N0}",section);
        if(GUI.Button(new Rect(29,333,145,39),"Add  [Space]")) AddSource();
        if(GUI.Button(new Rect(184,333,145,39),"Remove  [Backspace]")) RemoveSource();
        if(GUI.Button(new Rect(29,382,145,39),playing?"Pause  [P]":"Resume  [P]")) playing=!playing;
        if(GUI.Button(new Rect(184,382,145,39),wire?"Solid  [W]":"Wireframe  [W]")) ToggleWire();
        if(GUI.Button(new Rect(29,431,145,39),markers?"Hide centers  [M]":"Show centers  [M]")) markers=!markers;
        if(GUI.Button(new Rect(184,431,145,39),"Reset  [R]")) ResetDemo();
        GUI.DrawTexture(new Rect(29,506,300,1),rule);
        GUI.Label(new Rect(26,525,315,24),"Left / right arrow   Adjust isovalue",paragraph);
        GUI.Label(new Rect(26,555,315,24),"Left drag   Move nearest source",paragraph);
        GUI.Label(new Rect(26,585,315,24),"Right drag   Orbit camera",paragraph);
        GUI.Label(new Rect(395,28,400,30),wire?"WIREFRAME":"SHADED ISOSURFACE",eyebrow);
        GUI.Label(new Rect(395,57,450,24),playing?"Simulation running":"Simulation paused",paragraph);
        if (markers)
            for(int i=0;i<sources.Count;i++)
            {
                Vector3 p=view.WorldToScreenPoint(sources[i].center);
                float x=p.x/scale, y=(Screen.height-p.y)/scale;
                GUI.DrawTexture(new Rect(x-6,y-1,12,2),accent);
                GUI.DrawTexture(new Rect(x-1,y-6,2,12),accent);
                GUI.Label(new Rect(x+8,y-13,32,24),(i+1).ToString(),paragraph);
            }
    }

    void OnDestroy()
    {
        Destroy(mesh);
        Destroy(material);
        Destroy(panel);
        Destroy(rule);
        Destroy(accent);
    }
}

