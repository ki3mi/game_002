using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using EcoElectry.Unity.Bootstrap;

namespace EcoElectry.Unity.Rendering
{
    [DefaultExecutionOrder(31000)]
    public sealed class EcoLightingBenchTemporary : MonoBehaviour
    {
        private static string Folder => Path.Combine(Directory.GetParent(UnityEngine.Application.dataPath).FullName,"Measurements");
        private Camera view;
        private Light lamp;
        private float phase;
        private bool testing;
        private bool on = true;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Run()
        {
            if (!Environment.GetCommandLineArgs().Contains("-eco-lighting-qa")) return;
            var runner=new GameObject("Lighting QA");
            DontDestroyOnLoad(runner);
            runner.AddComponent<EcoLightingBenchTemporary>();
        }
        private IEnumerator Start()
        {
            Directory.CreateDirectory(Folder);
            UnityEngine.Application.runInBackground=true;
            QualitySettings.vSyncCount=0;
            UnityEngine.Application.targetFrameRate=-1;
            yield return SceneManager.LoadSceneAsync("Level01");
            yield return new WaitForSecondsRealtime(2);
            view=Camera.main;
            var explorer=FindFirstObjectByType<Player.HorrorCorridorExplorer>();
            lamp=(Light)typeof(Player.HorrorCorridorExplorer).GetField("flashlight",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(explorer);
            testing=true;
            var field=typeof(GamePreferences).GetField("lighting",BindingFlags.Static|BindingFlags.NonPublic);
            var timing=new FrameTiming[1];
            string path=Path.Combine(Folder,"frames.csv");
            File.WriteAllText(path,"run,quality,frames,wallP95,wallP99,cpuP95,cpuP99,gpuP95,gpuP99,gpuSamples\n");
            for(int run=0;run<3;run++) for(int n=0;n<2;n++)
            {
                int quality=((n+run)%2)*2;
                field.SetValue(null,quality);
                phase=0;
                yield return new WaitForSecondsRealtime(2);
                if(run==0){
                    ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"pasillo-"+quality+".png"));
                    yield return null;
                    on=false;
                    yield return new WaitForSecondsRealtime(.25f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"apagada-"+quality+".png"));
                    yield return null;on=true;
                }
                var wall=new List<double>(12000);
                var cpu=new List<double>(12000);
                var gpu=new List<double>(12000);
                var start=Time.realtimeSinceStartupAsDouble;
                var last=start;
                ulong stamp=0;
                while(Time.realtimeSinceStartupAsDouble-start<60){
                    phase=(float)(Time.realtimeSinceStartupAsDouble-start);
                    FrameTimingManager.CaptureFrameTimings();
                    yield return null;
                    var now=Time.realtimeSinceStartupAsDouble;
                    wall.Add((now-last)*1000);last=now;
                    if(FrameTimingManager.GetLatestTimings(1,timing)>0 && timing[0].frameStartTimestamp!=stamp){
                        stamp=timing[0].frameStartTimestamp;
                        if(timing[0].cpuFrameTime>0)cpu.Add(timing[0].cpuFrameTime);
                        if(timing[0].gpuFrameTime>0)gpu.Add(timing[0].gpuFrameTime);
                    }
                }
                wall.Sort();cpu.Sort();gpu.Sort();
                double P(List<double> a,float q)=>a.Count==0?0:a[(int)((a.Count-1)*q)];
                File.AppendAllText(path,FormattableString.Invariant($"{run},{quality},{wall.Count},{P(wall,.95f):F3},{P(wall,.99f):F3},{P(cpu,.95f):F3},{P(cpu,.99f):F3},{P(gpu,.95f):F3},{P(gpu,.99f):F3},{gpu.Count}\n"));
            }
            testing=false;
            Debug.Log("ECO BENCH COMPLETE "+Screen.width+"x"+Screen.height+" "+SystemInfo.graphicsDeviceName);
            UnityEngine.Application.Quit();
        }
        private void LateUpdate()
        {
            if(!testing || !view || !lamp)return;
            float t=phase*Mathf.PI/15;
            view.transform.SetPositionAndRotation(new Vector3(220,15.82f,3472.25f+4*Mathf.Sin(t)),Quaternion.Euler(3*Mathf.Sin(t*2),-32+42*Mathf.Sin(t*.5f),0));
            lamp.transform.SetPositionAndRotation(view.transform.TransformPoint(new Vector3(-.25f,-.23f,.4f)),view.transform.rotation*Quaternion.Euler(1,9,0));
            lamp.enabled=on;lamp.intensity=7.4f; lamp.shadows=LightShadows.Soft;
            SchoolAtmosphereFeature.Bind(view,lamp);
        }
    }
}
