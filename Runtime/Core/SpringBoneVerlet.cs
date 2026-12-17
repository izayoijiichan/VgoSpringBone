// ----------------------------------------------------------------------
// @Namespace : VgoSpringBone
// @Class     : SpringBoneVerlet
// ----------------------------------------------------------------------
namespace VgoSpringBone
{
    using System.Collections.Generic;
    using UnityEngine;

    /// <summary>
    /// Spring Bone Verlet
    /// </summary>
    /// <remarks>
    /// The base algorithm
    /// http://rocketjump.skr.jp/unity3d/109/ of @ricopin416
    /// </remarks>
    public class SpringBoneVerlet
    {
        /// <summary></summary>
        public SpringBoneTransformAccess headTransform;

        ///// <summary></summary>
        //public SpringBoneTransformAccess tailTransform;

        /// <summary>The bone axis.</summary>
        public Vector3 boneAxis;

        /// <summary>The bone length.</summary>
        public float boneLength;

        /// <summary>The parent bone rotation.</summary>
        public Quaternion parentRotation;

        /// <summary></summary>
        public Vector3 previousTailPosition;

        /// <summary></summary>
        public Vector3 currentTailPosition;

        /// <summary></summary>
        public Vector3 nextTailPosition;

        /// <summary>The drag force.</summary>
        public float dragForce;

        /// <summary>The stiffness force.</summary>
        public float stiffnessForce;

        /// <summary></summary>
        public Vector3 externalForce;

        ///// <summary>An array of spring bone collider.</summary>
        //public VgoSpringBoneColliderGroup[] colliderGroups;

        /// <summary>List of spring bone collider.</summary>
        public List<SpringBoneInternalCollider> colliders;

        /// <summary></summary>
        public float hitRadius;

        /// <summary>Whether the collider was a hit.</summary>
        public bool isHit;

        /// <summary>The head transform rotation.</summary>
        public Quaternion headTransformRotation;

        /// <summary>
        /// Create a new instance of SpringBoneVerlet with boneAxis and boneLength and hitRadius.
        /// </summary>
        /// <param name="boneAxis"></param>
        /// <param name="boneLength"></param>
        /// <param name="hitRadius"></param>
        public SpringBoneVerlet(Vector3 boneAxis, float boneLength, float hitRadius)
        {
            this.boneAxis = boneAxis;
            this.boneLength = boneLength;
            this.hitRadius = hitRadius;
        }

        /// <summary>
        /// Calculate next tail position.
        /// </summary>
        public void Calculate()
        {
            // verlet積分で次の位置を計算
            nextTailPosition = currentTailPosition
                + (currentTailPosition - previousTailPosition) * (1.0f - dragForce) // 前フレームの移動を継続する(減衰もあるよ)
                + parentRotation * headTransform.localRotation * boneAxis * stiffnessForce // 親の回転による子ボーンの移動目標
                + externalForce // 外力による移動量
                ;

            // 長さをboneLengthに強制
            nextTailPosition = headTransform.position + (nextTailPosition - headTransform.position).normalized * boneLength;

            // 衝突判定
            bool sweptHit = DetectSweptCollision(ref nextTailPosition);
            isHit = DetectCollision(ref nextTailPosition) || sweptHit;

            Quaternion aimVector = parentRotation * headTransform.localRotation;
            Quaternion aimRotation = Quaternion.FromToRotation(aimVector * boneAxis, nextTailPosition - headTransform.position);

            headTransformRotation = aimRotation * headTransform.rotation;
        }

        private bool DetectSweptCollision(ref Vector3 tailPosition)
        {
            if (boneLength <= 0.0f)
            {
                return false;
            }

            Vector3 start = currentTailPosition - headTransform.position;
            Vector3 end = tailPosition - headTransform.position;
            if (start.sqrMagnitude < 1e-10f || end.sqrMagnitude < 1e-10f)
            {
                return false;
            }

            start.Normalize();
            end.Normalize();
            float dot = Mathf.Clamp(Vector3.Dot(start, end), -1.0f, 1.0f);
            float angle = Mathf.Acos(dot);
            Vector3 tangent = end - start * dot;
            if (angle < 1e-6f)
            {
                return false;
            }
            if (tangent.sqrMagnitude < 1e-10f)
            {
                tangent = Vector3.Cross(start, Mathf.Abs(start.x) < 0.9f ? Vector3.right : Vector3.up);
            }
            tangent.Normalize();

            float firstAngle = angle;
            bool hit = false;
            foreach (SpringBoneInternalCollider collider in colliders)
            {
                float radius = hitRadius + collider.radius;
                Vector3 center = collider.position - headTransform.position;
                Vector3 startOffset = headTransform.position + start * boneLength - collider.position;
                float radiusSquared = radius * radius;
                float contactTolerance = Mathf.Max(1e-10f, radiusSquared * 1e-5f);
                if (radius <= 0.0f || startOffset.sqrMagnitude < radiusSquared - contactTolerance)
                {
                    continue;
                }

                // The tail follows a great-circle arc on the sphere of allowed bone positions.
                float a = Vector3.Dot(center, start);
                float b = Vector3.Dot(center, tangent);
                if (startOffset.sqrMagnitude <= radiusSquared + contactTolerance && b > 0.0f)
                {
                    firstAngle = 0.0f;
                    hit = true;
                    continue;
                }

                float amplitude = Mathf.Sqrt(a * a + b * b);
                float boundary = (boneLength * boneLength + center.sqrMagnitude - radius * radius) / (2.0f * boneLength);
                if (amplitude <= 0.0f || boundary >= amplitude || boundary < -amplitude)
                {
                    continue;
                }

                float entryAngle = Mathf.Atan2(b, a) - Mathf.Acos(Mathf.Clamp(boundary / amplitude, -1.0f, 1.0f));
                if (entryAngle < -1e-6f)
                {
                    entryAngle += 2.0f * Mathf.PI;
                }
                entryAngle = Mathf.Max(0.0f, entryAngle);
                if (entryAngle <= firstAngle)
                {
                    firstAngle = entryAngle;
                    hit = true;
                }
            }

            if (hit)
            {
                tailPosition = headTransform.position + boneLength * (start * Mathf.Cos(firstAngle) + tangent * Mathf.Sin(firstAngle));
            }

            return hit;
        }

        /// <summary>
        /// Detects collision.
        /// </summary>
        /// <param name="nextTailPosition"></param>
        /// <returns></returns>
        private bool DetectCollision(ref Vector3 nextTailPosition)
        {
            const int maxPasses = 8;
            bool isHit = false;

            // Later corrections can push the tail back into an earlier collider.
            for (int pass = 0; pass < maxPasses; pass++)
            {
                bool positionChanged = false;

                foreach (SpringBoneInternalCollider collider in colliders)
                {
                    float r = hitRadius + collider.radius;
                    float sqrRadius = r * r;
                    Vector3 ab = nextTailPosition - collider.position;
                    float sqrMagnitude = Vector3.SqrMagnitude(ab);

                    if (sqrMagnitude <= sqrRadius)
                    {
                        isHit = true;
                        if (sqrMagnitude < sqrRadius)
                        {
                            Vector3 previousPosition = nextTailPosition;
                            ResolveCollision(ref nextTailPosition, collider.position, r);
                            positionChanged |= (nextTailPosition - previousPosition).sqrMagnitude > 0.0f;
                        }
                    }
                }

                if (!positionChanged)
                {
                    break;
                }
            }

            return isHit;
        }

        private void ResolveCollision(ref Vector3 tailPosition, Vector3 colliderPosition, float radius)
        {
            Vector3 headToCollider = colliderPosition - headTransform.position;

            float distance = headToCollider.magnitude;

            if (boneLength <= 0.0f || distance <= 0.0f)
            {
                return;
            }

            Vector3 axis = headToCollider / distance;

            if (radius >= distance + boneLength)
            {
                // No point on the bone-length sphere is outside the collider.
                tailPosition = headTransform.position - axis * boneLength;
                return;
            }

            // Intersect the bone-length sphere with the expanded collider sphere.
            float cosAngle = Mathf.Clamp(
                (boneLength * boneLength + distance * distance - radius * radius) / (2.0f * boneLength * distance),
                -1.0f, 1.0f);

            Vector3 direction = (tailPosition - headTransform.position) / boneLength;

            Vector3 tangent = direction - axis * Vector3.Dot(direction, axis);

            if (tangent.sqrMagnitude < 1e-10f)
            {
                tangent = Vector3.Cross(axis, Mathf.Abs(axis.x) < 0.9f ? Vector3.right : Vector3.up);
            }

            tangent.Normalize();

            float sinAngle = Mathf.Sqrt(Mathf.Max(0.0f, 1.0f - cosAngle * cosAngle));

            tailPosition = headTransform.position + boneLength * (axis * cosAngle + tangent * sinAngle);
        }

        /// <summary>
        /// Draw Gizmo.
        /// </summary>
        /// <param name="color"></param>
        public void DrawGizmo(Color color)
        {
            Gizmos.color = Color.gray;
            Gizmos.DrawLine(currentTailPosition, previousTailPosition);
            Gizmos.DrawWireSphere(previousTailPosition, hitRadius);

            Gizmos.color = color;
            Gizmos.DrawLine(currentTailPosition, headTransform.position);
            Gizmos.DrawWireSphere(currentTailPosition, hitRadius);
        }
    }
}
