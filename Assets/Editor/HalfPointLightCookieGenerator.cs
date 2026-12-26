using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public class HalfPointLightCookieGenerator
{
    [MenuItem("Tools/Create Half PointLight Cookie")]
    public static void CreateCookie()
    {
        int width = 256;
        int height = 128; // Cubemap용 2:1 비율 (Equirectangular)
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);

        for (int y = 0; y < height; y++)
        {
            // 위쪽 절반(y >= height / 2)은 검은색(빛 차단), 아래쪽 절반은 하얀색(빛 통과)
            // 경계선 4픽셀 정도만 살짝 그라데이션을 주어 자연스럽게 블렌딩
            float t = Mathf.InverseLerp(height * 0.7f, height * 0.3f, y);
            Color col = new Color(t, t, t, t);

            for (int x = 0; x < width; x++)
            {
                tex.SetPixel(x, y, col);
            }
        }
        tex.Apply();

        string path = "Assets/HalfPointLightCookie.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path);

        // 자동으로 Unity Cookie(Cubemap) 타입으로 임포트 설정 변경
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Cookie;
            importer.textureShape = TextureImporterShape.TextureCube;
            importer.alphaSource = TextureImporterAlphaSource.FromGrayScale;
            importer.SaveAndReimport();
        }

        Debug.Log("반구형 PointLight Cookie 생성 완료: " + path);
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<Texture>(path);
    }

    [MenuItem("Tools/Create Debug Angle Cookie")]
    public static void CreateDebugCookie()
    {
        int width = 256;
        int height = 128;
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);

        for (int py = 0; py < height; py++)
        {
            // 위도(phi): -PI/2 (바닥) ~ +PI/2 (천장)
            float v = (py + 0.5f) / height;
            float phi = (v - 0.5f) * Mathf.PI;
            float dirY = Mathf.Sin(phi); // 실제 3D 공간의 수직 높이 (-1.0: 바닥, 0.0: 수평, +1.0: 천장)

            Color col;
            if (dirY >= 0.65f)
                col = Color.magenta;      // 천장 바로 위 가파른 각도 (2층 벽 침범 구역)
            else if (dirY >= 0.35f)
                col = Color.red;          // 위쪽 대각선 각도
            else if (dirY >= 0.10f)
                col = Color.yellow;       // 천장 주변 완만한 각도
            else if (dirY >= 0.0f)
                col = Color.green;        // 수평선 바로 위
            else
                col = Color.white;        // 수평선 아래 (1층 벽/바닥)

            for (int px = 0; px < width; px++)
            {
                tex.SetPixel(px, py, col);
            }
        }
        tex.Apply();

        string path = "Assets/DebugAngleCookie.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer != null)
        {
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);

            settings.textureType = TextureImporterType.Default;
            settings.textureShape = TextureImporterShape.TextureCube;
            settings.cubemapConvolution = TextureImporterCubemapConvolution.None;

            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        Debug.Log("실제 높이(dirY) 기준 디버그 쿠키 생성 완료!");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<Texture>(path);
    }

    [MenuItem("Tools/Create Final Ceiling Cookie")]
    public static void CreateFinalCookie()
    {
        int width = 256;
        int height = 128;
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);

        // 보라색(0.65 이상)만 정확히 차단하고, 1층 천장(0.35~0.60)은 부드럽게 밝힘
        float brightEnd = 0.35f;
        float darkStart = 0.62f;

        for (int py = 0; py < height; py++)
        {
            float v = (py + 0.5f) / height;
            float phi = (v - 0.5f) * Mathf.PI;
            float dirY = Mathf.Sin(phi);

            float t = Mathf.InverseLerp(darkStart, brightEnd, dirY);
            Color col = new Color(t, t, t, t);

            for (int px = 0; px < width; px++)
            {
                tex.SetPixel(px, py, col);
            }
        }
        tex.Apply();

        string path = "Assets/CeilingPointLightCookie.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer != null)
        {
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);

            settings.textureType = TextureImporterType.Cookie;
            settings.textureShape = TextureImporterShape.TextureCube;
            settings.alphaSource = TextureImporterAlphaSource.FromGrayScale;
            settings.cubemapConvolution = TextureImporterCubemapConvolution.None;

            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        Debug.Log("최종 천장용 PointLight Cookie 생성 완료: " + path);
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<Texture>(path);
    }
}
