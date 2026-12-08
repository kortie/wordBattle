//! 작은 도우미: 해시, 시각 문자열, 기본 경로.

use std::path::{Path, PathBuf};
use std::time::{SystemTime, UNIX_EPOCH};

use sha2::{Digest, Sha256};

/// 바이트의 SHA-256을 소문자 16진수로.
///
/// ```
/// use dict_builder::util::sha256_hex;
/// assert_eq!(
///     sha256_hex(b"abc"),
///     "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"
/// );
/// ```
pub fn sha256_hex(bytes: &[u8]) -> String {
    let digest = Sha256::digest(bytes);
    to_hex(digest.as_slice())
}

/// 바이트 열을 소문자 16진수로.
pub fn to_hex(bytes: &[u8]) -> String {
    const HEX: &[u8; 16] = b"0123456789abcdef";
    let mut s = String::with_capacity(bytes.len() * 2);
    for b in bytes {
        s.push(char::from(HEX[usize::from(b >> 4)]));
        s.push(char::from(HEX[usize::from(b & 0x0f)]));
    }
    s
}

/// 지금 시각(UTC)을 `YYYY-MM-DDTHH:MM:SSZ`로. 앱 DB 안에는 넣지 않는다(manifest·스테이징 전용).
pub fn now_utc_rfc3339() -> String {
    let secs = SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .map(|d| d.as_secs())
        .unwrap_or(0);
    format_unix_utc(secs)
}

/// 유닉스 초를 UTC `YYYY-MM-DDTHH:MM:SSZ`로.
///
/// ```
/// use dict_builder::util::format_unix_utc;
/// assert_eq!(format_unix_utc(0), "1970-01-01T00:00:00Z");
/// assert_eq!(format_unix_utc(1_798_675_200), "2026-12-31T00:00:00Z");
/// ```
pub fn format_unix_utc(secs: u64) -> String {
    let days = i64::try_from(secs / 86_400).unwrap_or(0);
    let rem = secs % 86_400;
    let (y, m, d) = civil_from_days(days);
    format!(
        "{y:04}-{m:02}-{d:02}T{:02}:{:02}:{:02}Z",
        rem / 3600,
        (rem % 3600) / 60,
        rem % 60
    )
}

/// Howard Hinnant의 날짜 계산(1970-01-01부터 날 수 → 연월일).
fn civil_from_days(z: i64) -> (i64, u32, u32) {
    let z = z + 719_468;
    let era = z.div_euclid(146_097);
    let doe = z.rem_euclid(146_097);
    let yoe = (doe - doe / 1460 + doe / 36_524 - doe / 146_096) / 365;
    let y = yoe + era * 400;
    let doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
    let mp = (5 * doy + 2) / 153;
    let d = doy - (153 * mp + 2) / 5 + 1;
    let m = if mp < 10 { mp + 3 } else { mp - 9 };
    let y = if m <= 2 { y + 1 } else { y };
    (
        y,
        u32::try_from(m).unwrap_or(1),
        u32::try_from(d).unwrap_or(1),
    )
}

/// `core/` 폴더(이 크레이트 기준 `../..`). 기본 경로 계산에 쓴다.
pub fn core_dir() -> PathBuf {
    let here = Path::new(env!("CARGO_MANIFEST_DIR"));
    let core = here.join("..").join("..");
    core.canonicalize().unwrap_or(core)
}

/// 기본 원본 폴더: `core/data/raw/korean-dict-nikl-master`
pub fn default_raw_dir() -> PathBuf {
    core_dir()
        .join("data")
        .join("raw")
        .join("korean-dict-nikl-master")
}

/// 기본 스테이징 DB: `core/data/staging/staging.db`
pub fn default_staging_path() -> PathBuf {
    core_dir().join("data").join("staging").join("staging.db")
}

/// 기본 앱 DB 출력 폴더: `core/data/build/dict`
pub fn default_out_dir() -> PathBuf {
    core_dir().join("data").join("build").join("dict")
}

/// 기본 차이 비교 기준 DB: `core/data/build/baseline/words.sqlite` (빌드가 덮어쓰지 않음, gitignore됨)
pub fn default_baseline_path() -> PathBuf {
    core_dir()
        .join("data")
        .join("build")
        .join("baseline")
        .join("words.sqlite")
}

/// 기본 빌드 리포트: `core/data/build/report/build_report.json` (앱 번들 폴더 밖)
pub fn default_report_path() -> PathBuf {
    core_dir()
        .join("data")
        .join("build")
        .join("report")
        .join("build_report.json")
}

/// 기본 규칙·수작업 목록 폴더: `core/tools/dict-builder/lists`
pub fn default_lists_dir() -> PathBuf {
    Path::new(env!("CARGO_MANIFEST_DIR")).join("lists")
}
