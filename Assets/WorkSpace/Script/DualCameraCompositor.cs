using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Main Cameraにアタッチして、2つのVirtual Cameraからの映像を透過合成するスクリプト
/// Multi-pass VRのステレオレンダリングとPC環境の両方に対応
/// </summary>
public class DualCameraCompositor : MonoBehaviour
{
    [Header("Virtual Cameras")]
    [SerializeField] private Camera _virtualCameraEnv1;
    [SerializeField] private Camera _virtualCameraEnv2;

    [Header("Layer Settings")]
    [Tooltip("Layers that capture Virtual Camera Env1")]
    [SerializeField] private LayerMask _layerMaskCameraEnv1 = -1;
    [Tooltip("Layers that capture Virtual Camera Env2")]
    [SerializeField] private LayerMask _layerMaskCameraEnv2 = -1;

    [Header("Main Camera Clipping Planes")]
    [SerializeField] private float _mainCameraNearClip = 0.15f;
    [SerializeField] private float _mainCameraFarClip = 1000f;

    [Header("Alpha Settings")]
    [SerializeField, Range(0f, 1f)] private float _alphaEnvL = 0.5f;
    [SerializeField, Range(0f, 1f)] private float _alphaEnvR = 0.5f;

    [Header("Render Textures")]
    [SerializeField] private int _renderTextureWidth = 2048;
    [SerializeField] private int _renderTextureHeight = 2048;
    [SerializeField] private int _depthBuffer = 24;

    private Camera _mainCamera;

    // 左右の目用のRenderTexture
    private RenderTexture renderTexture1Left;
    private RenderTexture renderTexture1Right;
    private RenderTexture renderTexture2Left;
    private RenderTexture renderTexture2Right;

    private Material compositeMaterial;
    private Camera.MonoOrStereoscopicEye currentEye;
    private bool isStereoMode = false;

    private void Awake()
    {
        if (!ValidateAssigned())
        {
            enabled = false;
            return;
        }
    }

    private bool ValidateAssigned()
    {
        bool _isValid = true;

        _mainCamera = GetComponent<Camera>();
        if (_mainCamera == null)
        {
            Debug.LogError("Main Camera component not found on this GameObject.", this);
            _isValid = false;
        }

        if (_virtualCameraEnv1 == null)
        {
            Debug.LogError("_virtualCameraEnvL is NOT assigned.", this);
            _isValid = false;
        }

        if (_virtualCameraEnv2 == null)
        {
            Debug.LogError("_virtualCameraEnvR is NOT assigned.", this);
            _isValid = false;
        }

        return _isValid;
    }

    private void Start()
    {
        CreateRenderTextures();
        SetupVirtualCameras();

        // Main CameraのClipping Planesを設定
        _mainCamera.nearClipPlane = _mainCameraNearClip;
        _mainCamera.farClipPlane = _mainCameraFarClip;

        // 合成用マテリアルの作成
        Shader compositeShader = Shader.Find("Custom/DualCameraComposite");
        if (compositeShader == null)
        {
            Debug.LogError("Custom/DualCameraComposite shader not found!");
            return;
        }
        compositeMaterial = new Material(compositeShader);

        // ステレオモードかどうかを判定
        isStereoMode = _mainCamera.stereoEnabled;

        Debug.Log($"DualCameraCompositor initialized. Stereo mode: {isStereoMode}");

        // コールバックを登録
        Camera.onPreRender += OnCameraPreRender;
    }

    private void CreateRenderTextures()
    {
        RenderTextureDescriptor desc = new RenderTextureDescriptor(
            _renderTextureWidth,
            _renderTextureHeight,
            RenderTextureFormat.ARGB32,
            _depthBuffer
        );

        desc.sRGB = true;
        desc.dimension = UnityEngine.Rendering.TextureDimension.Tex2D;

        renderTexture1Left = new RenderTexture(desc);
        renderTexture1Left.name = "VirtualCamera1_Left";
        renderTexture1Left.Create();

        renderTexture1Right = new RenderTexture(desc);
        renderTexture1Right.name = "VirtualCamera1_Right";
        renderTexture1Right.Create();

        renderTexture2Left = new RenderTexture(desc);
        renderTexture2Left.name = "VirtualCamera2_Left";
        renderTexture2Left.Create();

        renderTexture2Right = new RenderTexture(desc);
        renderTexture2Right.name = "VirtualCamera2_Right";
        renderTexture2Right.Create();
    }

    private void SetupVirtualCameras()
    {
        // Main Cameraの設定
        // PC環境でOnRenderImageを確実に呼ぶため、cullingMaskを1に設定
        _mainCamera.clearFlags = CameraClearFlags.SolidColor;
        _mainCamera.backgroundColor = new Color32(75, 75, 75, 255);
        _mainCamera.cullingMask = 1; // Default layerのみ（何もない想定）

        // Virtual Camera Env-Lの設定
        _virtualCameraEnv1.enabled = false;
        _virtualCameraEnv1.clearFlags = CameraClearFlags.SolidColor;
        _virtualCameraEnv1.backgroundColor = new Color32(0, 0, 0, 0);
        _virtualCameraEnv1.cullingMask = _layerMaskCameraEnv1;
        _virtualCameraEnv1.stereoTargetEye = StereoTargetEyeMask.None;

        // Virtual Camera Env-Rの設定
        _virtualCameraEnv2.enabled = false;
        _virtualCameraEnv2.clearFlags = CameraClearFlags.SolidColor;
        _virtualCameraEnv2.backgroundColor = new Color32(0, 0, 0, 0);
        _virtualCameraEnv2.cullingMask = _layerMaskCameraEnv2;
        _virtualCameraEnv2.stereoTargetEye = StereoTargetEyeMask.None;
    }

    private void OnCameraPreRender(Camera cam)
    {
        if (cam != _mainCamera) return;

        // 現在レンダリング中の目を取得
        currentEye = cam.stereoActiveEye;

        // ステレオモードの判定を更新
        isStereoMode = cam.stereoEnabled;

        if (isStereoMode)
        {
            // VRモード：左右の目に応じてレンダリング
            bool isLeftEye = (currentEye == Camera.MonoOrStereoscopicEye.Left);
            Camera.StereoscopicEye eye = isLeftEye ? Camera.StereoscopicEye.Left : Camera.StereoscopicEye.Right;

            SyncVirtualCameraTransform(_virtualCameraEnv1, cam, eye, isStereoMode);
            SyncVirtualCameraTransform(_virtualCameraEnv2, cam, eye, isStereoMode);

            if (isLeftEye)
            {
                RenderVirtualCamera(_virtualCameraEnv1, renderTexture1Left);
                RenderVirtualCamera(_virtualCameraEnv2, renderTexture2Left);
            }
            else
            {
                RenderVirtualCamera(_virtualCameraEnv1, renderTexture1Right);
                RenderVirtualCamera(_virtualCameraEnv2, renderTexture2Right);
            }
        }
        else
        {
            // PCモード：Monoレンダリング（Leftテクスチャのみ使用）
            SyncVirtualCameraTransform(_virtualCameraEnv1, cam, Camera.StereoscopicEye.Left, isStereoMode);
            SyncVirtualCameraTransform(_virtualCameraEnv2, cam, Camera.StereoscopicEye.Left, isStereoMode);

            RenderVirtualCamera(_virtualCameraEnv1, renderTexture1Left);
            RenderVirtualCamera(_virtualCameraEnv2, renderTexture2Left);
        }
    }

    private void SyncVirtualCameraTransform(Camera virtualCam, Camera sourceCam, Camera.StereoscopicEye eye, bool useStereo)
    {
        if (virtualCam == null) return;

        virtualCam.fieldOfView = sourceCam.fieldOfView;
        virtualCam.nearClipPlane = sourceCam.nearClipPlane;
        virtualCam.farClipPlane = sourceCam.farClipPlane;

        if (useStereo && sourceCam.stereoEnabled)
        {
            // VRモード：ステレオ行列を使用
            Matrix4x4 viewMatrix = sourceCam.GetStereoViewMatrix(eye);
            Matrix4x4 projectionMatrix = sourceCam.GetStereoProjectionMatrix(eye);
            virtualCam.worldToCameraMatrix = viewMatrix;
            virtualCam.projectionMatrix = projectionMatrix;
        }
        else
        {
            // PCモード：通常のTransformを使用
            virtualCam.transform.position = sourceCam.transform.position;
            virtualCam.transform.rotation = sourceCam.transform.rotation;
            virtualCam.ResetProjectionMatrix();
        }
    }

    private void RenderVirtualCamera(Camera cam, RenderTexture rt)
    {
        if (cam == null || rt == null) return;

        RenderTexture previousRT = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = previousRT;
    }

    private void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (compositeMaterial == null)
        {
            Graphics.Blit(source, destination);
            return;
        }

        // ステレオモードに応じて適切なテクスチャを選択
        RenderTexture layer1Tex, layer2Tex;

        if (isStereoMode)
        {
            // VRモード：左右の目に応じて選択
            bool isLeftEye = (currentEye == Camera.MonoOrStereoscopicEye.Left);
            layer1Tex = isLeftEye ? renderTexture1Left : renderTexture1Right;
            layer2Tex = isLeftEye ? renderTexture2Left : renderTexture2Right;
        }
        else
        {
            // PCモード：Leftテクスチャを使用
            layer1Tex = renderTexture1Left;
            layer2Tex = renderTexture2Left;
        }

        if (layer1Tex == null || layer2Tex == null)
        {
            Graphics.Blit(source, destination);
            return;
        }

        // シェーダーにテクスチャと透過度を設定
        compositeMaterial.SetTexture("_MainTex", source);
        compositeMaterial.SetTexture("_Layer1Tex", layer1Tex);
        compositeMaterial.SetTexture("_Layer2Tex", layer2Tex);
        compositeMaterial.SetFloat("_Layer1Alpha", _alphaEnvL);
        compositeMaterial.SetFloat("_Layer2Alpha", _alphaEnvR);

        // 合成してレンダリング
        Graphics.Blit(source, destination, compositeMaterial);
    }

    private void OnDestroy()
    {
        Camera.onPreRender -= OnCameraPreRender;

        if (renderTexture1Left != null) renderTexture1Left.Release();
        if (renderTexture1Right != null) renderTexture1Right.Release();
        if (renderTexture2Left != null) renderTexture2Left.Release();
        if (renderTexture2Right != null) renderTexture2Right.Release();

        if (compositeMaterial != null) Destroy(compositeMaterial);
    }

    public void SetCamera1Alpha(float alpha)
    {
        _alphaEnvL = Mathf.Clamp01(alpha);
    }

    public void SetCamera2Alpha(float alpha)
    {
        _alphaEnvR = Mathf.Clamp01(alpha);
    }
}