
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class MultiCraneStationSetup
{
    private static readonly string[] RootNames =
    {
        "ClawMachine",
        "MainCrane1",
        "HandPhysicsRoot",
        "RopeAnchor",
        "RopeLine",
        "Prize",
        "PrizeManager",
        "CraneController",
        "DifficultyManager",
        "Point Light",
        "PrizeResultCamera"
    };

    [MenuItem("Tools/Multi Crane/Create Second Crane")]
    private static void Setup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        Scene scene = SceneManager.GetActiveScene();

        if (scene.name != "MultiCraneGame")
        {
            Debug.LogError("MultiCraneGameを開いてください。");
            return;
        }

        var roots = new Dictionary<string, GameObject>();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            roots[root.name] = root;
        }

        if (roots.ContainsKey("CraneStation1") ||
            roots.ContainsKey("CraneStation2"))
        {
            Debug.LogWarning("既に2台化されています。");
            return;
        }

        foreach (string name in RootNames)
        {
            if (!roots.ContainsKey(name))
            {
                Debug.LogError("対象が見つかりません：" + name);
                return;
            }
        }

        if (!roots.ContainsKey("OrbitCameras"))
        {
            Debug.LogError("OrbitCamerasがありません。");
            return;
        }

        Transform orbitRoot = roots["OrbitCameras"].transform;

        Transform center1 = orbitRoot.Find("OrbitCenter1");
        Transform center2 = orbitRoot.Find("OrbitCenter2");

        Transform camera1 = orbitRoot.Find("OrbitCamera1");
        Transform camera2 = orbitRoot.Find("OrbitCamera2");

        if (!center1 || !center2 || !camera1 || !camera2)
        {
            Debug.LogError("球面カメラの構成を確認してください。");
            return;
        }

        if (!EditorUtility.DisplayDialog(
            "Multi Crane",
            "既存のクレーンをまとめて複製します。",
            "Create",
            "Cancel"))
        {
            return;
        }

        Undo.IncrementCurrentGroup();

        int group = Undo.GetCurrentGroup();

        Undo.SetCurrentGroupName("Create Second Crane");

        try
        {
            Vector3 offset =
                center2.position - center1.position;

            // 1台目の関連オブジェクトをまとめる。
            GameObject station1 =
                new GameObject("CraneStation1");

            Undo.RegisterCreatedObjectUndo(
                station1, "Create Station 1");

            foreach (string name in RootNames)
            {
                Undo.SetTransformParent(
                    roots[name].transform,
                    station1.transform,
                    "Group Crane Objects");
            }

            // 参照関係を保ったまま2台目を複製する。
            GameObject station2 =
                UnityEngine.Object.Instantiate(station1);

            station2.name = "CraneStation2";

            station2.transform.position =
                station1.transform.position + offset;

            Undo.RegisterCreatedObjectUndo(
                station2, "Create Station 2");

            Transform main2 =
                station2.transform.Find("MainCrane1");

            Transform controller2 =
                station2.transform.Find("CraneController");

            Transform difficulty2 =
                station2.transform.Find("DifficultyManager");

            Transform prizeManager2 =
                station2.transform.Find("PrizeManager");

            CraneUnit crane =
                main2.GetComponent<CraneUnit>();

            CraneOperationManager operation =
                controller2.GetComponent<CraneOperationManager>();

            // 2台目の参照が1台目を指していないか確認。
            VerifyLocal(
                crane, station2.transform,
                "mainCrane",
                "mainLifMag",
                "centerLifMag",
                "claw",
                "descentContactManager",
                "prizeGrabber",
                "prizeDropPoint",
                "prizeResultPresenter",
                "prizeExitDetector",
                "prizeManager"
            );

            VerifyLocal(
                operation, station2.transform,
                "crane"
            );

            VerifyLocal(
                difficulty2.GetComponent<DifficultyManager>(),
                station2.transform,
                "prizeManager",
                "crane",
                "clawScaleRoot"
            );

            VerifyLocal(
                station2.GetComponentInChildren<HandSuspension>(true),
                station2.transform,
                "ropeTopPoint",
                "ropeLengthTarget",
                "ropeAnchor"
            );

            VerifyLocal(
                station2.GetComponentInChildren<PrizeExitDetector>(true),
                station2.transform,
                "crane"
            );

            VerifyArrayLocal(
                prizeManager2.GetComponent<PrizeManager>(),
                station2.transform,
                "prizes"
            );

            VerifyArrayLocal(
                prizeManager2.GetComponent<PrizeManager>(),
                station2.transform,
                "spawnPoints"
            );

            foreach (Joint joint in
                station2.GetComponentsInChildren<Joint>(true))
            {
                if (joint.connectedBody != null &&
                    !joint.connectedBody.transform.IsChildOf(
                        station2.transform))
                {
                    throw new Exception(
                        "Jointの参照先が不正：" + joint.name);
                }
            }

            main2.name = "MainCrane2";
            controller2.name = "CraneController2";

            // 2台目が既存の結果UIを操作しないようにする。
            SerializedObject craneSO =
                new SerializedObject(crane);

            craneSO.FindProperty("resultDisplay")
                .objectReferenceValue = null;

            craneSO.ApplyModifiedProperties();

            // 重複した補助カメラを無効化。
            foreach (Camera cam in
                station2.GetComponentsInChildren<Camera>(true))
            {
                Undo.RecordObject(cam, "Disable Camera");
                cam.enabled = false;
            }

            foreach (AudioListener listener in
                station2.GetComponentsInChildren<AudioListener>(true))
            {
                Undo.RecordObject(listener, "Disable AudioListener");
                listener.enabled = false;
            }

            // 2台目のキーボード操作。
            SetInt(operation, "inputMode", 0);

            SetInt(operation, "forwardKey",
                (int)KeyCode.Keypad2);

            SetInt(operation, "backwardKey",
                (int)KeyCode.Keypad8);

            SetInt(operation, "positiveXKey",
                (int)KeyCode.Keypad4);

            SetInt(operation, "negativeXKey",
                (int)KeyCode.Keypad6);

            SetInt(operation, "liftToggleKey",
                (int)KeyCode.Keypad0);

            SetInt(operation, "clawToggleKey",
                (int)KeyCode.Keypad5);

            // 球面カメラの独立操作。
            CraneOrbitCamera orbit1 =
                camera1.GetComponent<CraneOrbitCamera>();

            CraneOrbitCamera orbit2 =
                camera2.GetComponent<CraneOrbitCamera>();

            SetBool(orbit1, "keyboardEnabled", true);
            SetBool(orbit2, "keyboardEnabled", true);

            SetInt(orbit2, "leftKey",
                (int)KeyCode.Keypad7);

            SetInt(orbit2, "rightKey",
                (int)KeyCode.Keypad9);

            SetInt(orbit2, "upKey",
                (int)KeyCode.Keypad1);

            SetInt(orbit2, "downKey",
                (int)KeyCode.Keypad3);

            SetInt(orbit2, "resetKey",
                (int)KeyCode.KeypadPeriod);

            // Display 1を左右に分割。
            Camera cam1 = camera1.GetComponent<Camera>();
            Camera cam2 = camera2.GetComponent<Camera>();

            Undo.RecordObject(cam1, "Set Left Camera");
            Undo.RecordObject(cam2, "Set Right Camera");

            cam1.targetDisplay = 0;
            cam2.targetDisplay = 0;

            cam1.rect = new Rect(0f, 0f, 0.5f, 1f);
            cam2.rect = new Rect(0.5f, 0f, 0.5f, 1f);

            // 景品数をテスト用の2個から5個に戻す。
            PrizeManager prizes1 =
                roots["PrizeManager"].GetComponent<PrizeManager>();

            PrizeManager prizes2 =
                prizeManager2.GetComponent<PrizeManager>();

            SetInt(prizes1, "prizeCount", 5);
            SetInt(prizes2, "prizeCount", 5);

            SetBool(prizes1, "randomizePrizeSelection", true);
            SetBool(prizes2, "randomizePrizeSelection", true);

            EditorSceneManager.MarkSceneDirty(scene);

            Undo.CollapseUndoOperations(group);

            Selection.activeGameObject = station2;

            Debug.Log("クレーン2台化完了");
        }
        catch (Exception e)
        {
            Undo.RevertAllDownToGroup(group);

            Debug.LogError(
                "2台化を中止し、変更を取り消しました。\n" + e);
        }
    }

    private static void VerifyLocal(
        Component component,
        Transform root,
        params string[] fields)
    {
        if (!component)
        {
            throw new Exception("Componentがありません。");
        }

        SerializedObject so =
            new SerializedObject(component);

        foreach (string field in fields)
        {
            SerializedProperty property =
                so.FindProperty(field);

            if (property == null)
            {
                throw new Exception(
                    "設定が見つかりません：" + field);
            }

            CheckReference(
                property.objectReferenceValue,
                root,
                field
            );
        }
    }

    private static void VerifyArrayLocal(
        Component component,
        Transform root,
        string field)
    {
        SerializedObject so =
            new SerializedObject(component);

        SerializedProperty array =
            so.FindProperty(field);

        if (array == null ||
            !array.isArray ||
            array.arraySize == 0)
        {
            throw new Exception(
                "配列が見つかりません：" + field);
        }

        for (int i = 0; i < array.arraySize; i++)
        {
            CheckReference(
                array.GetArrayElementAtIndex(i)
                    .objectReferenceValue,
                root,
                field + "[" + i + "]"
            );
        }
    }

    private static void CheckReference(
        UnityEngine.Object value,
        Transform root,
        string field)
    {
        Transform target = null;

        if (value is Component component)
        {
            target = component.transform;
        }
        else if (value is GameObject obj)
        {
            target = obj.transform;
        }

        if (!target || !target.IsChildOf(root))
        {
            throw new Exception(
                "参照先が不正です：" + field);
        }
    }

    private static void SetInt(
        Component component,
        string field,
        int value)
    {
        SerializedObject so =
            new SerializedObject(component);

        so.FindProperty(field).intValue = value;

        so.ApplyModifiedProperties();
    }

    private static void SetBool(
        Component component,
        string field,
        bool value)
    {
        SerializedObject so =
            new SerializedObject(component);

        so.FindProperty(field).boolValue = value;

        so.ApplyModifiedProperties();
    }
}
