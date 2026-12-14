# ADR-0067: BLE 대결 연결 유지 — 죽은 링크 판정 6초 → 10초, 연결 우선순위 HIGH (BLE Proximity 0.1.1)

- 상태: 승인(Accepted) — 2026-12-14 사용자 지시("타임아웃을 10초로 늘리고 연결우선순위설정도 하자")
- 날짜: 2026-12-14
- 결정자: 사용자 지시
- 관련 요구사항: R6
- 관련 ADR: [ADR-0052](ADR-0052-nearby-versus-host-authoritative-over-ble-proximity.md)(끊김 처리), [ADR-0055](ADR-0055-dependency-ble-proximity-library-vendored-aar-no-qr.md)(라이브러리 반입 — 0.1.0 → 0.1.1로 보완)

## 맥락

- 가까운 친구와 대결 중 연결이 자주 끊긴다는 실기기 보고(2026-12-14).
- 대결 동안 두 기기는 OS 페어링 없이 **GATT 세션 링크 하나를 계속 열어 두고** 그 위로 행동·view·event를 주고받는다. 클라이언트는 2초(`keepalive_ms`)마다 PING을 보내고, 양쪽 모두 `link_timeout_ms`(6초) 동안 아무것도 못 받으면 링크를 끊는다. 이 두 값은 라이브러리 설정에서도 "잠정"이다.
- 라이브러리 0.1.0은 연결 뒤 MTU만 요청하고 연결 우선순위는 요청하지 않아 Android 기본(균형) 연결 간격을 쓴다. 일부 기기에서는 절전 때문에 패킷이 늦거나 링크 감시 시간 초과(GATT status 8)로 끊긴다.

## 결정

1. 앱의 `proximity-default.yaml`에서 `transport.link_timeout_ms`를 **6000 → 10000**으로 바꾼다. `keepalive_ms`(2초)와 재연결 유예(`client_reconnect_ms` 10초·`host_grace_ms` 15초), 끊김 합 상한 30초(ADR-0052)는 그대로 둔다.
2. 라이브러리를 **0.1.1**로 올린다. 바뀐 것은 하나다: `DuplexGattClient`가 연결되면 곧바로 `requestConnectionPriority(CONNECTION_PRIORITY_HIGH)`를 요청한다(실패하면 기본 간격으로 그대로 쓴다). 연결을 맺는 쪽(central)만 요청할 수 있으므로 합류하는 기기가 요청하고, 연결 간격은 링크 양쪽에 적용된다. 확인용 임시 링크와 세션 링크 모두 같은 클라이언트를 쓰므로 둘 다 HIGH다.
3. 공개 API·설정 키·권한은 바뀌지 않는다. 파일은 ADR-0055대로 `android/app/libs/`에 체크섬과 함께 둔다.

## 결과

- 좋아지는 것: 잠깐 신호가 약해져도 10초까지는 끊지 않는다. 연결 간격이 짧아져(대략 7.5~15ms) 링크 감시 시간 초과가 줄고 행동·view가 빨리 오간다.
- 나빠지는 것: 상대 앱이 정말 죽었을 때 알아채는 데 최대 10초가 걸린다(전보다 4초 늦다). 그 뒤 재연결 유예가 따로 흐르므로 "다시 연결하고 있어요" 화면이 그만큼 늦게 뜬다. HIGH 간격은 대결 동안 배터리를 조금 더 쓴다.
- 확인 필요(실기기): 두 기기로 몇 판을 해서 끊김이 줄었는지, 끊길 때 logcat `BluetoothGatt`의 status 값(8·19·133 등), 앱을 강제 종료했을 때 상대 화면이 10초 남짓 뒤 "다시 연결하고 있어요"로 바뀌는지.
- 영향받는 파일: `android/app/src/main/assets/proximity-default.yaml`, `android/app/libs/`(AAR·JAR·`SHA256SUMS`·`README.md`·`DEPENDENCIES.md`), `android/app/build.gradle.kts`, `docs/architecture.md` §12.11.4. Rust·계약 불변.
- 라이브러리 저장소(`ble_proximity`): `proximity-platform`의 `DuplexGattClient.kt`, `gradle.properties`의 버전. 라이브러리 기본 설정(`config/default.yaml`)의 `link_timeout_ms`는 바꾸지 않았다.
- 되돌리기 비용: 낮음. 설정 값 하나와 AAR 교체.
