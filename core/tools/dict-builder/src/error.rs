//! dict-builder 에러 타입.

use std::path::{Path, PathBuf};

use thiserror::Error;

/// dict-builder에서 생길 수 있는 에러.
#[derive(Debug, Error)]
#[non_exhaustive]
pub enum BuildError {
    /// 파일·폴더 입출력 실패.
    #[error("파일 입출력 실패: {path}: {source}")]
    Io {
        /// 문제가 된 경로
        path: PathBuf,
        /// 원래 에러
        #[source]
        source: std::io::Error,
    },

    /// SQLite 오류.
    #[error("SQLite 오류: {0}")]
    Sqlite(#[from] rusqlite::Error),

    /// 원본 XML을 읽지 못했다.
    #[error("XML 파싱 실패: {path} (바이트 위치 {position}): {message}")]
    Xml {
        /// 원본 파일
        path: PathBuf,
        /// 오류가 난 바이트 위치(제어 문자 제거 뒤 기준)
        position: u64,
        /// 파서 메시지
        message: String,
    },

    /// JSON 직렬화 실패.
    #[error("JSON 오류: {0}")]
    Json(#[from] serde_json::Error),

    /// 규칙·목록 파일 형식 오류.
    #[error("규칙 파일 형식 오류: {path}:{line}: {message}")]
    Rules {
        /// 규칙 파일
        path: PathBuf,
        /// 줄 번호(1부터)
        line: usize,
        /// 설명
        message: String,
    },

    /// 원본 폴더 안에 사전 폴더(`stdict`·`opendict`·`krdict`)가 없거나 XML이 하나도 없다.
    #[error("원본 사전 폴더가 없거나 XML 파일이 없습니다: {0}")]
    MissingDict(PathBuf),

    /// 스테이징 DB가 현재 원본과 다르다(먼저 `stage`를 실행해야 한다).
    #[error("스테이징 DB가 현재 원본과 다릅니다(바뀐 사전: {dicts}). 먼저 `dict-builder stage`를 실행하세요. 무시하려면 --allow-stale")]
    StaleStaging {
        /// 바뀐 사전 이름(쉼표로 구분)
        dicts: String,
    },

    /// 스테이징 DB에 적재된 사전이 없다.
    #[error("스테이징 DB에 적재된 사전이 없습니다: {0}. 먼저 `dict-builder stage`를 실행하세요")]
    EmptyStaging(PathBuf),

    /// 작업 스레드가 비정상 종료했다.
    #[error("작업 스레드 오류: {0}")]
    Worker(String),

    /// 그 밖의 잘못된 입력.
    #[error("{0}")]
    Invalid(String),
}

/// dict-builder의 결과 타입.
pub type Result<T> = std::result::Result<T, BuildError>;

/// 입출력 에러에 경로를 붙이는 도우미.
pub(crate) trait IoContext<T> {
    /// 에러가 나면 `path`를 붙여 [`BuildError::Io`]로 바꾼다.
    fn at(self, path: &Path) -> Result<T>;
}

impl<T> IoContext<T> for std::io::Result<T> {
    fn at(self, path: &Path) -> Result<T> {
        self.map_err(|source| BuildError::Io {
            path: path.to_path_buf(),
            source,
        })
    }
}
