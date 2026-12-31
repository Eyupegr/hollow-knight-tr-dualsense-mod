using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

public static class EyupegrBanner
{
    private static bool dualSenseBooted;

    public static void Attach(Text versionText)
    {
        try
        {
            if (versionText != null)
            {
                versionText.horizontalOverflow = HorizontalWrapMode.Overflow;

                Font baseFont = versionText.font;
                bool hasUmlaut = false;
                if (baseFont != null)
                {
                    baseFont.RequestCharactersInTexture("Ey\u00fcpegr", versionText.fontSize, versionText.fontStyle);
                    hasUmlaut = baseFont.HasCharacter('\u00fc');
                }

                if (hasUmlaut)
                {
                    if (versionText.text == null || !versionText.text.Contains("Ey\u00fcpegr"))
                    {
                        versionText.text = (versionText.text ?? "") + "   Ey\u00fcpegr";
                    }
                }
                else
                {
                    if (versionText.transform.Find("EyupegrTitle") == null)
                    {
                        GameObject go = new GameObject(
                            "EyupegrTitle",
                            typeof(RectTransform),
                            typeof(CanvasRenderer),
                            typeof(Text)
                        );
                        go.layer = versionText.gameObject.layer;
                        go.transform.SetParent(versionText.transform, false);

                        RectTransform rt = go.GetComponent<RectTransform>();
                        rt.anchorMin = new Vector2(0f, 0.5f);
                        rt.anchorMax = new Vector2(0f, 0.5f);
                        rt.pivot = new Vector2(0f, 0.5f);
                        rt.anchoredPosition = new Vector2(versionText.preferredWidth + 14f, 0f);
                        rt.sizeDelta = new Vector2(400f, 60f);

                        Text label = go.GetComponent<Text>();
                        label.text = "Ey\u00fcpegr";
                        label.fontSize = versionText.fontSize;
                        label.color = versionText.color;
                        label.alignment = TextAnchor.MiddleLeft;
                        label.horizontalOverflow = HorizontalWrapMode.Overflow;
                        label.verticalOverflow = VerticalWrapMode.Overflow;
                        label.raycastTarget = false;
                        label.font = Font.CreateDynamicFontFromOSFont(
                            new string[] { "Georgia", "Palatino Linotype", "Segoe UI", "Arial" },
                            versionText.fontSize
                        );
                    }
                }

                Debug.Log("[EyupegrTitle] Ey\u00fcpegr placed next to version number.");
            }
        }
        catch (Exception ex)
        {
            Debug.LogError("[EyupegrTitle] Banner failed: " + ex);
        }

        BootDualSense();
    }

    private static void BootDualSense()
    {
        if (dualSenseBooted) return;
        dualSenseBooted = true;
        try
        {
            string dllDir = Path.GetDirectoryName(typeof(EyupegrBanner).Assembly.Location);
            string dsPath = Path.Combine(dllDir, "DualSenseNative.dll");
            if (!File.Exists(dsPath))
            {
                Debug.Log("[EyupegrTitle] DualSenseNative.dll not found at: " + dsPath);
                return;
            }
            Assembly dsAsm = Assembly.LoadFrom(dsPath);
            Type modType = dsAsm.GetType("DualSenseMod");
            if (modType == null)
            {
                Debug.LogError("[EyupegrTitle] DualSenseMod type not found.");
                return;
            }
            MethodInfo initMethod = modType.GetMethod("Init", BindingFlags.Public | BindingFlags.Static);
            if (initMethod == null)
            {
                Debug.LogError("[EyupegrTitle] DualSenseMod.Init not found.");
                return;
            }
            initMethod.Invoke(null, null);
        }
        catch (Exception ex)
        {
            Debug.LogError("[EyupegrTitle] Failed to boot DualSenseNative: " + ex);
        }
    }
}
