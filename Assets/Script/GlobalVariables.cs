using GameFramework;
using UnityEditor.ShaderGraph.Internal;
using UnityEngine;

public class GlobalVariables : SingletonMonoBehaviour<GlobalVariables>
{
    public float gv_Gravity = -28f;
    public float gv_MaxGravitySpeed = -12f;
    public bool gv_EnableSoftCharacterSeparation = true;

    public float gv_MaxSelectableInteractionSearchRange = 3f;
    public float gv_CriticalDamageMultiplier = 1.5f;

    public float gv_ProjectileGravity = -9.8f;
    
    public float gv_RopeSwingGravity = -25f;
    public float gv_RopeSwingFrictionDamping = 0.25f;
    public float gv_RopeAnchorSearchDistance = 15f;
    public float gv_RopeSwingMinLength = 0.5f;
}
