//! 패닉이 C 쪽으로 넘어가지 않게 막는 곳 (`docs/ffi-contract.md` §1.2, §6.3, §6.4).
//!
//! - 모든 `extern "C"` 함수의 본문은 [`guard`] 안에서 돈다.
//! - 잡은 패닉의 문구는 쓰지 않는다(단어가 섞일 수 있다). **위치(파일:줄)만** 남긴다.
//! - 경계 안에서 난 패닉은 표준 오류로도 찍지 않는다(Rust는 로그를 남기지 않는다).

use std::cell::{Cell, RefCell};
use std::panic::{self, AssertUnwindSafe};
use std::sync::Once;

thread_local! {
    /// 이 스레드가 지금 FFI 경계 안에 있는 깊이.
    static DEPTH: Cell<u32> = const { Cell::new(0) };
    /// 경계 안에서 마지막으로 난 패닉의 위치.
    static LAST_PANIC_LOCATION: RefCell<Option<String>> = const { RefCell::new(None) };
}

static INSTALL_HOOK: Once = Once::new();

/// 패닉 훅을 한 번만 건다. 경계 안의 패닉은 위치만 기억하고, 그 밖의 패닉은 이전 훅에 넘긴다.
fn install_hook() {
    INSTALL_HOOK.call_once(|| {
        let previous = panic::take_hook();
        panic::set_hook(Box::new(move |info| {
            let inside = DEPTH.try_with(|depth| depth.get() > 0).unwrap_or(false);
            if !inside {
                previous(info);
                return;
            }
            let location = info
                .location()
                .map(|location| format!("{}:{}", location.file(), location.line()));
            // 스레드 지역 저장소가 이미 정리됐거나 빌려 간 중이면 위치를 버린다(다시 패닉하지 않는다).
            let _ = LAST_PANIC_LOCATION.try_with(|slot| {
                if let Ok(mut slot) = slot.try_borrow_mut() {
                    *slot = location;
                }
            });
        }));
    });
}

/// 경계에 들어와 있는 동안 깊이를 올려 둔다.
struct Inside;

impl Inside {
    fn enter() -> Self {
        let _ = DEPTH.try_with(|depth| depth.set(depth.get().saturating_add(1)));
        Inside
    }
}

impl Drop for Inside {
    fn drop(&mut self) {
        let _ = DEPTH.try_with(|depth| depth.set(depth.get().saturating_sub(1)));
    }
}

/// `body`를 실행한다. 패닉하면 잡아서 `Err(개발자용 문구)`를 돌려준다. 문구에는 위치만 들어 있다.
pub(crate) fn guard<T>(body: impl FnOnce() -> T) -> Result<T, String> {
    let _inside = Inside::enter();
    let result = panic::catch_unwind(AssertUnwindSafe(|| {
        install_hook();
        body()
    }));
    match result {
        Ok(value) => Ok(value),
        Err(payload) => {
            // 내용물을 해제하다가 다시 패닉할 수 있으므로 해제하지 않고 버린다(§6.3).
            std::mem::forget(payload);
            let location = LAST_PANIC_LOCATION
                .try_with(|slot| slot.try_borrow_mut().ok().and_then(|mut slot| slot.take()))
                .ok()
                .flatten();
            Err(match location {
                Some(location) => format!("panic at {location}"),
                None => "panic at an unknown location".to_string(),
            })
        }
    }
}

#[cfg(test)]
mod tests {
    use super::guard;

    #[test]
    fn a_panic_is_caught_and_only_its_location_is_reported() {
        let secret = "차표";
        let message = guard(|| -> u32 { panic!("{secret} 를 처리하다 실패") }).unwrap_err();
        assert!(message.starts_with("panic at "), "{message}");
        assert!(message.contains("boundary.rs:"), "{message}");
        assert!(!message.contains(secret), "{message}");
    }

    #[test]
    fn a_normal_return_passes_through() {
        assert_eq!(guard(|| 7), Ok(7));
    }

    #[test]
    fn nested_guards_each_catch_their_own_panic() {
        let outer = guard(|| {
            let inner = guard(|| -> u32 { panic!("안쪽") });
            assert!(inner.is_err());
            1
        });
        assert_eq!(outer, Ok(1));
    }
}
