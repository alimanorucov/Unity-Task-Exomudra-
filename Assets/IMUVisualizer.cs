using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;
using System.Globalization;

public class IMUVisualizer : MonoBehaviour
{
    [Header("References")]
    public TextAsset csvFile;
    public VideoPlayer videoPlayer;
    public GameObject sensorObject; // 3D cube reference

    [Header("Coordinate Mapping")]
    public Vector3 axisMultiplier = new Vector3(1, 1, 1); // adjust signs to match physical orientation

    private Quaternion[] rotations;
    private float sampleInterval;
    private bool ready = false;

    void Start()
    {
        if (!InitializeCSVData()) return;
        if (!InitializeVideoPlayer()) return;

        // If video is prepared and we have rotations, start playing.
        if (videoPlayer.isPrepared)
        {
            ready = true;
            videoPlayer.Play();
        }
        else
        {
            videoPlayer.prepareCompleted += OnVideoPrepared;
            videoPlayer.Prepare();
        }
    }

    void OnVideoPrepared(VideoPlayer vp)
    {
        // safe to compute sample interval now
        if (rotations == null || rotations.Length == 0)
        {
            Debug.LogError("No rotation samples parsed.");
            return;
        }

        sampleInterval = (float)vp.clip.length / (float)rotations.Length;
        Debug.Log($"Calculated timestep: {sampleInterval} seconds per sample. Total samples: {rotations.Length}, Video length: {vp.clip.length} seconds");
        ready = true;
        vp.Play();
    }

    bool InitializeCSVData()
    {
        if (csvFile == null)
        {
            Debug.LogError("CSV file not assigned!");
            return false;
        }

        string[] lines = csvFile.text.Split(new[] { '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
        var list = new List<Quaternion>(lines.Length);

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (string.IsNullOrEmpty(line)) continue;

            // skip header if present: try detect non-numeric header
            if (i == 0 && line.ToLower().Contains("roll")) continue;

            string[] fields = line.Split(',');
            if (fields.Length < 3) continue;

            if (!float.TryParse(fields[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float roll)) continue;
            if (!float.TryParse(fields[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float pitch)) continue;
            if (!float.TryParse(fields[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float yaw)) continue;

            // Map CSV (roll, pitch, yaw) -> Unity (x,y,z)
            Vector3 unityEuler = new Vector3(
                roll * axisMultiplier.x,
                pitch * axisMultiplier.y,
                yaw * axisMultiplier.z
            );

            list.Add(Quaternion.Euler(unityEuler));
        }

        if (list.Count == 0)
        {
            Debug.LogError("No valid CSV rotation rows parsed.");
            return false;
        }

        rotations = list.ToArray();
        return true;
    }

    bool InitializeVideoPlayer()
    {
        if (videoPlayer == null || videoPlayer.clip == null)
        {
            Debug.LogError("Video player or clip not assigned!");
            return false;
        }

        // If clip is already ready, compute sampleInterval here
        if (rotations != null && rotations.Length > 0 && videoPlayer.isPrepared)
        {
            sampleInterval = (float)videoPlayer.clip.length / rotations.Length;
            Debug.Log($"Calculated timestep: {sampleInterval} seconds per sample. Total samples: {rotations.Length}, Video length: {videoPlayer.clip.length} seconds");
        }

        return true;
    }

    void Update()
    {
        if (!ready || videoPlayer == null || !videoPlayer.isPlaying || rotations == null || rotations.Length == 0) return;

        float currentVideoTime = (float)videoPlayer.time;
        float exactIndex = currentVideoTime / sampleInterval;
        int idx = Mathf.FloorToInt(exactIndex);
        idx = Mathf.Clamp(idx, 0, rotations.Length - 1);

        // fractional part for interpolation
        float t = Mathf.Clamp01(exactIndex - idx);

        Quaternion finalRot = rotations[idx];
        if (idx < rotations.Length - 1)
            finalRot = Quaternion.Slerp(rotations[idx], rotations[idx + 1], t);

        if (sensorObject != null)
            sensorObject.transform.rotation = finalRot;
        else
            transform.rotation = finalRot;
    }
}
