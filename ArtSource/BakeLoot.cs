using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Rendering;
using System;
using System.Reflection;
using System.Collections.Generic;
// Run from the project root with unity command script eval -- --file ArtSource/BakeLoot.cs
var flags=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance;
var t=typeof(Suika.UI.SuikaUISystem).Assembly.GetType("Suika.UI.DockStage");
var dock=Activator.CreateInstance(t,new VisualElement());
object Get(string n)=>t.GetField(n,flags).GetValue(dock);
void Call(string method,params object[] args)=>t.GetMethod(method,flags).Invoke(dock,args);
var models=(Dictionary<string,Mesh>)Get("models");
var surface=(Material)Get("surface");
var cb=(CommandBuffer)Get("commands");
var props=(MaterialPropertyBlock)Get("props");
var prev=RenderTexture.active;
void Save(RenderTexture rt,string path){
    RenderTexture.active=rt;
    var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGBA32,false);
    tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
    System.IO.File.WriteAllBytes(path,tex.EncodeToPNG());
    RenderTexture.active=prev;
    UnityEngine.Object.DestroyImmediate(tex);
}
var sheet=new RenderTexture(1536,1024,24,RenderTextureFormat.ARGB32){antiAliasing=4};
try {
    sheet.Create();
    cb.Clear();
    cb.SetRenderTarget(sheet);
    cb.ClearRenderTarget(true,true,Color.clear);
    Call("SetSurface",Color.white,0);
    props.SetMatrix("_DockProjection",GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(0,1536,0,1024,1,1600),true)*Matrix4x4.Translate(new Vector3(0,0,-800)));
    for(int k=0;k<6;k++) cb.DrawMesh(models["Coin"+k],Matrix4x4.TRS(new Vector3(256+512*(k%3),768-512*(k/3),0),Quaternion.Euler(3,-6,0),Vector3.one *508f),surface,0,0,props);
    Graphics.ExecuteCommandBuffer(cb);
    Save(sheet,"Assets/Resources/VaultTokens.png");
    Call("RenderVault",.45f,true);
    Call("End");
    Save((RenderTexture)Get("target"),"Temp/VaultClosing.png");
    Call("RenderVault",1f,true);
    Call("End");
    Save((RenderTexture)Get("target"),"Assets/Resources/VaultLobby.png");
    Call("RenderVault",1f,false);
    void Coin(int tier,float x,float y,float size,bool chip=false,int depth=0)=>Call("Piece",tier,new Vector2(x,y),size,0f,chip,depth,Color.white,false);
    Coin(1,270,206,62);
    Coin(3,169,796,145); Coin(5,342,772,187);
    Coin(2,231,672,115); Coin(4,367,610,133);
    Coin(0,149,700,53); Coin(1,152,630,76);
    Call("End");
    Save((RenderTexture)Get("target"),"ArtSource/DockPreview.png");
} finally {
    RenderTexture.active=prev;
    cb.Release();
    foreach(var mesh in models.Values)UnityEngine.Object.DestroyImmediate(mesh);
    UnityEngine.Object.DestroyImmediate(surface);
    UnityEngine.Object.DestroyImmediate((RenderTexture)Get("target"));
    UnityEngine.Object.DestroyImmediate(sheet);
}
return UnityEditor.ShaderUtil.GetShaderMessages(Resources.Load<Shader>("DockSurface"));
