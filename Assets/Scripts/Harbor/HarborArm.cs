using UnityEngine;

internal sealed class HarborArm
{
    readonly Transform upper;
    readonly Transform forearm;
    readonly Transform wrist;
    readonly Quaternion wristBasis;
    readonly Digit[] fingers = new Digit[5];
    readonly bool left;

    public HarborArm(Animator animator, bool left)
    {
        this.left = left;
        upper = animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
        forearm = animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
        wrist = animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        HumanBodyBones first = left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal;
        for (int i = 0; i < fingers.Length; i++)
        {
            int firstJoint = (int)first + i * 3;
            fingers[i] = new Digit(animator, firstJoint);
        }

        Vector3 forward = fingers[2].Base.position - wrist.position;
        Vector3 across = fingers[1].Base.position - fingers[4].Base.position;
        wristBasis = Quaternion.Inverse(wrist.rotation) * Quaternion.LookRotation(forward, across);
    }

    public void Place(Vector3 target, Quaternion palm, Vector3 pole, float wrap)
    {
        Vector3 shoulder = upper.position;
        float upperLength = Vector3.Distance(shoulder, forearm.position);
        float foreLength = Vector3.Distance(forearm.position, wrist.position);
        Vector3 toGrip = target - shoulder;
        Vector3 reach = toGrip.normalized;
        float distance = Mathf.Clamp(toGrip.magnitude, Mathf.Abs(upperLength - foreLength) + 0.003f,
            upperLength + foreLength - 0.005f);
        Vector3 bend = Vector3.ProjectOnPlane(pole, reach).normalized;
        if (bend.sqrMagnitude < 0.01f)
            bend = Vector3.ProjectOnPlane(Vector3.down, reach).normalized;

        float along = (upperLength * upperLength - foreLength * foreLength + distance * distance) / (2f * distance);
        float outward = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
        Vector3 elbow = shoulder + reach * along + bend * outward;
        Vector3 hand = shoulder + reach * distance;
        AimBone(upper, forearm, elbow);
        AimBone(forearm, wrist, hand);
        wrist.rotation = palm * Quaternion.Inverse(wristBasis);

        Vector3 inside = palm * (left ? Vector3.right : Vector3.left);
        Vector3 towardFingers = palm * Vector3.forward;
        fingers[0].Curl((inside + towardFingers * 0.9f).normalized, new Vector3(19f, 21f, 12f) * wrap);
        for (int i = 1; i < fingers.Length; i++)
        {
            // The trigger finger rests along the frame. The remaining fingers wrap the handle.
            Vector3 angles = !left && i == 1 ? new Vector3(6f, 16f, 10f) : new Vector3(44f, 63f, 35f);
            fingers[i].Curl(inside, angles * wrap);
        }
    }

    static void AimBone(Transform bone, Transform child, Vector3 target)
    {
        Vector3 from = child.position - bone.position;
        Vector3 to = target - bone.position;
        bone.rotation = Quaternion.FromToRotation(from, to) * bone.rotation;
    }

    sealed class Digit
    {
        readonly Transform[] joints = new Transform[3];
        readonly Quaternion[] rest = new Quaternion[3];
        readonly Vector3 axis;

        public Transform Base => joints[0];

        public Digit(Animator animator, int first)
        {
            for (int i = 0; i < joints.Length; i++)
            {
                joints[i] = animator.GetBoneTransform((HumanBodyBones)(first + i));
                rest[i] = joints[i].localRotation;
            }
            axis = joints[0].InverseTransformDirection((joints[1].position - joints[0].position).normalized);
        }

        public void Curl(Vector3 inside, Vector3 angles)
        {
            // Find one hinge direction in the uncurled digit and keep it as the finger folds.
            for (int i = 0; i < joints.Length; i++)
                joints[i].localRotation = rest[i];
            Vector3 hinge = Vector3.Cross(joints[0].TransformDirection(axis), inside).normalized;
            for (int i = 0; i < joints.Length; i++)
                joints[i].rotation = Quaternion.AngleAxis(angles[i], hinge) * joints[i].rotation;
        }
    }
}
