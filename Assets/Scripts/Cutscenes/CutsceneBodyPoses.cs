using UnityEngine;
using UnityEngine.Playables;

namespace CoopGame
{
    /// <summary>
    /// Sits on a cutscene player stand-in and tells its figure (<see cref="PlayerCubeRig.SetCutscenePose"/>) which
    /// special pose to show while its Timeline plays: climbing a wall, pulling over a rail, diving head first, stuck in
    /// the ground, pushing and popping out of it, lying in bed and getting up. Windows are in Timeline seconds. Only a picture: play mode only,
    /// runs on every machine like the rest of the Timeline.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public class CutsceneBodyPoses : MonoBehaviour
    {
        [System.Serializable]
        public struct Window
        {
            public PlayerCubeRig.CutscenePose pose;
            public float start, end;
        }

        [SerializeField] PlayableDirector director;
        [SerializeField] PlayerCubeRig rig;
        [Tooltip("Climbing: how far in front of the figure's feet the wall is (metres).")]
        [SerializeField] float wallDistance = 0.75f;
        [Tooltip("Lying in bed / getting up: where the figure lies (its feet; body along the up axis, face forward).")]
        [SerializeField] Transform anchor;
        [SerializeField] Window[] windows = new Window[0];

        void Update()
        {
            if (!Application.isPlaying || rig == null || director == null) return;
            var pose = PlayerCubeRig.CutscenePose.None;
            float clock = 0f, length = 1f;
            if (director.state == PlayState.Playing)
            {
                double now = director.time;
                foreach (var w in windows)
                    if (now >= w.start && now < w.end)
                    {
                        pose = w.pose;
                        clock = (float)(now - w.start);
                        length = w.end - w.start;
                    }
            }
            if (anchor != null) rig.SetCutsceneAnchor(anchor);
            rig.SetCutscenePose(pose, clock, length, wallDistance);
        }

        void OnDisable()
        {
            if (rig != null) rig.SetCutscenePose(PlayerCubeRig.CutscenePose.None, 0f, 1f, wallDistance);
        }

        /// <summary>Editor setup.</summary>
        public void Setup(PlayableDirector director, PlayerCubeRig rig, float wallDistance, Window[] windows)
        {
            this.director = director;
            this.rig = rig;
            this.wallDistance = wallDistance;
            this.windows = windows;
        }

        /// <summary>Editor setup with a bed (lying / getting up): anchor = where it lies, bedEdge = how far behind the actor the bed ends.</summary>
        public void Setup(PlayableDirector director, PlayerCubeRig rig, float bedEdge, Transform anchor, Window[] windows)
        {
            Setup(director, rig, bedEdge, windows);
            this.anchor = anchor;
        }
    }
}
