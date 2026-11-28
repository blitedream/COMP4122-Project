using System;
using System.Collections;
using System.IO;
using UnityEngine;
namespace KitchenRumble.Pvp {
public sealed class PvpCapture : MonoBehaviour {
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Init(){if(Array.IndexOf(Environment.GetCommandLineArgs(),"-pvpCapture")>=0)new GameObject("Preview capture").AddComponent<PvpCapture>();}
 IEnumerator Start(){yield return new WaitForSeconds(8);var cam=Camera.main;if(cam==null)yield break;var target=new RenderTexture(1280,720,24);var previous=cam.targetTexture;var active=RenderTexture.active;cam.targetTexture=target;cam.Render();RenderTexture.active=target;var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();string path=Path.Combine(Application.dataPath,"../Preview.png");File.WriteAllBytes(path,tex.EncodeToPNG());cam.targetTexture=previous;RenderTexture.active=active;Destroy(tex);Destroy(target);Debug.Log("[PVP] CAPTURE "+path);}
}}
