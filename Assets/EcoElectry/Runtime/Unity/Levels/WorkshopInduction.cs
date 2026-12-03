using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    internal sealed class WorkshopInduction
    {
        internal const float Pitch = .94f;
        private readonly List<(double Start, double End, string Caption)> cues = new();
        private readonly AudioClip[] recordings;
        private readonly AudioSource voice;
        private const double SeekTolerance = .085;
        private int index;
        private float startedAt, duration, seekBy, pausedAt;
        private bool cueQueued, cuePlaying, suspended;
        private WorkshopStep waitingFor;

        internal WorkshopInduction(TextAsset asset, AudioClip[] recordings, Transform television)
        {
            this.recordings = recordings ?? System.Array.Empty<AudioClip>();
            if (television != null)
            {
                var emitter = new GameObject("Voz de Sr. Black");
                emitter.transform.SetParent(television, false);
                voice = GameplayAudio.AddSource(emitter, 12f);
                voice.spatialBlend = .24f;
                voice.pitch = Pitch;
                voice.volume = .87f;
                emitter.AddComponent<AudioLowPassFilter>().cutoffFrequency = 5800f;
            }
            if (asset == null) return;
            double time = 0;
            foreach (string row in asset.text.Split('\n'))
            {
                string[] fields = row.TrimEnd('\r').Split('\t');
                if (fields.Length != 3 ||
                    !double.TryParse(fields[1], NumberStyles.Float,CultureInfo.InvariantCulture,out double length) || length <= 0) continue;
                cues.Add((time,time+length,fields[2]));
                time += length;
            }
        }

        internal void Tick(IntroductionVhs vhs, WorkshopTraining training, IntroductionDrivingCall dialogue, bool pause)
        {
            if (!vhs.Screening || vhs.Player == null || (!vhs.Player.isPrepared && !cuePlaying)) return;
            var player = vhs.Player;
            if (pause || vhs.PausedByViewer)
            {
                if (!suspended)
                {
                    suspended = true;
                    pausedAt = Time.unscaledTime;
                    voice?.Pause();
                    player.Pause();
                }
                return;
            }
            if (suspended)
            {
                suspended = false;
                startedAt += Time.unscaledTime - pausedAt;
                if (cuePlaying)
                {
                    voice?.UnPause();
                    if (player.time < cues[index].End - SeekTolerance) player.Play();
                }
            }
            if (waitingFor != WorkshopStep.None)
            {
                if (!training.StepComplete(waitingFor)) return;
                waitingFor = WorkshopStep.None;
                training.SetFilmStep(WorkshopStep.None);
            }
            if (index >= cues.Count)
            {
                vhs.FinishGuided();
                training?.EndGuidedSession();
                dialogue.HideGuardLine();
                return;
            }
            var cue = cues[index];
            if (!cueQueued)
            {
                var clip = index < recordings.Length ? recordings[index] : null;
                duration = clip != null ? clip.length / Pitch : (float)(cue.End - cue.Start);
                if (voice != null) voice.clip = clip;
                player.Pause();
                if (System.Math.Abs(player.time - cue.Start) > SeekTolerance) player.time = cue.Start;
                seekBy = Time.unscaledTime + .75f;
                cueQueued = true;
            }
            if (!cuePlaying)
            {
                if (System.Math.Abs(player.time - cue.Start) > SeekTolerance && Time.unscaledTime < seekBy) return;
                player.playbackSpeed = (float)(cue.End-cue.Start) / Mathf.Max(.15f,duration);
                dialogue.ShowSceneLine("Sr. Black",cue.Caption);
                player.Play();
                if (voice != null && voice.clip != null) voice.Play();
                startedAt = Time.unscaledTime;
                cuePlaying = true;
                return;
            }
            if (player.time >= cue.End - .027 && player.isPlaying) player.Pause();
            if (Time.unscaledTime - startedAt < duration || (voice != null && voice.isPlaying)) return;
            player.Pause();
            dialogue.HideGuardLine();
            index++;
            cueQueued = cuePlaying = false;
            WorkshopStep next = GateAfter(index);
            if (training == null || next == WorkshopStep.None || training.StepComplete(next)) return;
            waitingFor = next;
            training.SetFilmStep(next);
        }

        internal void Stop()
        {
            if (voice != null) voice.Stop();
        }

        private static WorkshopStep GateAfter(int completed) => completed switch
        {
            8 => WorkshopStep.Devices,
            10 => WorkshopStep.Protection,
            11 => WorkshopStep.Flashlight,
            12 => WorkshopStep.Batteries,
            13 => WorkshopStep.TestFlashlight,
            15 => WorkshopStep.Lights,
            18 => WorkshopStep.Boards,
            19 => WorkshopStep.Isolate,
            20 => WorkshopStep.Restore,
            _ => WorkshopStep.None
        };
    }

    internal enum WorkshopStep { None, Devices, Protection, Flashlight, Batteries, TestFlashlight, Lights, Boards, Isolate, Restore }
}
