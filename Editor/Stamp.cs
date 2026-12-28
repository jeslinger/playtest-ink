using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace Eslinger.Playtest
{
    public class Stamp : IProcessSceneWithReport
    {
        public int callbackOrder=>0;
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if(report==null || (report.summary.options&BuildOptions.Development)==0 ||
                report.summary.platformGroup!=BuildTargetGroup.Standalone || scene.buildIndex>0) return;
            var go=new GameObject("Playtest Revision");
            SceneManager.MoveGameObjectToScene(go,scene);
            go.AddComponent<BuildRevision>().commit=BuildRevision.Read();
        }
    }
}
