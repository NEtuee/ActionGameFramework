using UnityEngine;
using System.Collections.Generic;

public class SmartDeepParallax : MonoBehaviour
{
    public Transform targetCamera;
    public float multiplier = 0.1f;

    private Vector3 lastCameraPosition;
    private List<ChildData> parallaxTargets = new List<ChildData>();

    struct ChildData {
        public Transform tf;
        public float factor;
        public ParticleSystem ps; // 파티클 시스템 개별 관리
    }

    void Start()
    {
        if (targetCamera == null) targetCamera = Camera.main.transform;
        lastCameraPosition = targetCamera.position;

        // 탐색 시작
        FindParallaxTargets(transform);
    }

    void FindParallaxTargets(Transform current)
    {
        foreach (Transform child in current)
        {
            // 1. 그룹 태그가 있는 경우 (한 몸 취급)
            if (child.GetComponent<ParallaxGroupTag>() != null)
            {
                AddTarget(child);
                // 그룹 내부 자식은 더 이상 탐색하지 않음
            }
            else
            {
                // 2. 파티클 시스템 또는 스프라이트 렌더러 확인
                var ps = child.GetComponent<ParticleSystem>();
                var sr = child.GetComponent<SpriteRenderer>();

                if (ps != null || sr != null)
                {
                    AddTarget(child, ps);
                }

                // 하위 자식 재귀 탐색
                if (child.childCount > 0)
                {
                    FindParallaxTargets(child);
                }
            }
        }
    }

    void AddTarget(Transform t, ParticleSystem ps = null)
    {
        // 파티클 시스템이 있다면 최적화를 위해 시뮬레이션 공간을 Local로 강제
        if (ps != null)
        {
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
        }

        parallaxTargets.Add(new ChildData {
            tf = t,
            factor = t.position.z * multiplier,
            ps = ps
        });
    }

    void LateUpdate()
    {
        if (targetCamera == null) return;

        Vector3 cameraDelta = targetCamera.position - lastCameraPosition;
        if (cameraDelta == Vector3.zero) return;

        foreach (var target in parallaxTargets)
        {
            // Z값 기반 이동량 계산
            float moveX = cameraDelta.x * target.factor;
            float moveY = cameraDelta.y * target.factor;
            
            // Transform 이동 (Local Simulation인 파티클은 부모를 따라감)
            target.tf.position += new Vector3(moveX, moveY, 0);
        }

        lastCameraPosition = targetCamera.position;
    }
}