using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
namespace Covenant.Editor {
 public sealed class MobileBuildOrientation:IPreprocessBuildWithReport {
  public int callbackOrder=>0;
  public void OnPreprocessBuild(BuildReport report){
   if(report.summary.platform!=BuildTarget.Android&&report.summary.platform!=BuildTarget.iOS)return;
   PlayerSettings.defaultInterfaceOrientation=UIOrientation.AutoRotation;
   PlayerSettings.allowedAutorotateToPortrait=false;
   PlayerSettings.allowedAutorotateToPortraitUpsideDown=false;
   PlayerSettings.allowedAutorotateToLandscapeLeft=true;
   PlayerSettings.allowedAutorotateToLandscapeRight=true;
  }
 }
}