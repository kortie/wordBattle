//! XML 1.0에서 허용되지 않는 C0 제어 문자 제거.
//!
//! 기초사전 일부 파일(아랍어 대역어 안)에 U+0008 같은 제어 문자가 있다(`docs/dictionary-data.md` §3.0).
//! 파싱 전에 **바이트 단위로** 지운다. UTF-8에서 0x00~0x1F 바이트는 여러 바이트 글자의 일부로
//! 나타나지 않으므로 바이트 단위 제거가 안전하다. 탭(0x09)·줄바꿈(0x0A)·캐리지 리턴(0x0D)은 남긴다.

/// 지운 제어 문자 한 개의 위치.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct RemovedControlChar {
    /// 원본 파일에서의 바이트 위치(0부터)
    pub byte_offset: u64,
    /// 원본 파일에서의 줄 번호(1부터)
    pub line: u64,
    /// 지운 바이트 값
    pub byte: u8,
}

/// XML 1.0이 허용하지 않는 C0 제어 문자인지.
fn is_forbidden(b: u8) -> bool {
    b < 0x20 && b != b'\t' && b != b'\n' && b != b'\r'
}

/// `bytes`에서 XML 비허용 제어 문자를 지우고, 지운 위치를 원본 기준으로 돌려준다.
///
/// ```
/// use dict_builder::sanitize::strip_xml_control_chars;
///
/// let mut data = b"<a>\n<b v=\"x\x08y\"/></a>".to_vec();
/// let removed = strip_xml_control_chars(&mut data);
/// assert_eq!(data, b"<a>\n<b v=\"xy\"/></a>".to_vec());
/// assert_eq!(removed.len(), 1);
/// assert_eq!(removed[0].byte_offset, 11);
/// assert_eq!(removed[0].line, 2);
/// assert_eq!(removed[0].byte, 0x08);
/// ```
pub fn strip_xml_control_chars(bytes: &mut Vec<u8>) -> Vec<RemovedControlChar> {
    if !bytes.iter().any(|b| is_forbidden(*b)) {
        return Vec::new();
    }
    let mut removed = Vec::new();
    let mut line: u64 = 1;
    let mut offset: u64 = 0;
    bytes.retain(|b| {
        let here = offset;
        offset += 1;
        if *b == b'\n' {
            line += 1;
        }
        if is_forbidden(*b) {
            removed.push(RemovedControlChar {
                byte_offset: here,
                line,
                byte: *b,
            });
            false
        } else {
            true
        }
    });
    removed
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn keeps_tab_lf_cr_and_multibyte() {
        let original = "가\t나\r\n다".as_bytes().to_vec();
        let mut data = original.clone();
        assert!(strip_xml_control_chars(&mut data).is_empty());
        assert_eq!(data, original);
    }

    #[test]
    fn removes_nul_and_escape() {
        let mut data = vec![b'a', 0x00, b'b', 0x1B, b'c'];
        let removed = strip_xml_control_chars(&mut data);
        assert_eq!(data, b"abc".to_vec());
        assert_eq!(
            removed.iter().map(|r| r.byte_offset).collect::<Vec<_>>(),
            vec![1, 3]
        );
    }
}
