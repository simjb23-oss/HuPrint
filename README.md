<p align="center"><img src="pc/icon/huprint.png" width="96"></p>

# 휴프린트 미니 (HuPrint Mini) — 블루투스 열전사 미니 프린터용

> 회사 프린터를 연결하는 「휴프린트」(HuPrinter)와는 다른 프로그램입니다.

유다오(有道) 미니 프린터(有道打印机 · 咕咕机 계열 BLE 열전사 프린터)를 **중국 앱 로그인 없이** 블루투스로 바로 인쇄합니다.

| | 어디서 | 어떻게 |
|---|---|---|
| **모바일판** | 안드로이드 크롬 | **https://simjb23-oss.github.io/HuPrint/** 를 열고 [프린터 연결] |
| **PC판** | 윈도우 10 · 11 (블루투스 있는 PC) | `HuPrint.exe` 실행 → [찾기] → [연결] → [인쇄] |

- 인터넷으로 보내는 것이 없습니다. 글 · 사진을 그 자리에서 흑백 점으로 바꿔 블루투스로만 보냅니다.
- 휴대폰의 有道打印机 앱은 꺼 두세요(프린터는 한 번에 한 기기만 연결됩니다).
- 아이폰 사파리는 웹 블루투스를 지원하지 않아 모바일판을 쓸 수 없습니다.

## 할 수 있는 것

- **글**: 한국어 그대로(그림으로 바꿔 보냄), 글자 크기 · 굵게 · 가운데 · 날짜 붙이기
- **그림 · 사진**: 파일 열기 · 끌어 놓기 · Ctrl+V(PC) · 카메라(모바일), 밝기, 가로 사진 자동 회전, 점 섞기(사진처럼)
- **진하기 1~10**, 여러 장, 배터리 · 종이 없음 표시, 긴 그림은 1200줄씩 나눠 보냄

## 신호 (요약)

```
서비스 0000ff00-…  쓰기 ff02 · 알림 ff01
프레임 AA | LEN(2B LE) | CMD | TLV… | SUM   SUM = (0x56 − Σ) & 0xFF
인쇄   예열 0x00×2048 → BMP(384폭, 1bpp)를 1024B 씩 cmd 0x04 [0x0B 총수 · 0x0C 순번 · 0x08 조각]
       → 알림 cmd 0x04 의 0x0C 가 총수가 되면 → 마무리 cmd 0x01
진하기 cmd 0x03 [0x02 = 1..10]
```

## 빌드 (PC판)

```powershell
powershell -File pc\build.ps1          # .NET Framework 4 csc + 윈도우 기본 블루투스(WinRT), 따로 깔 것 없음
pc\HuPrint.exe --selftest out.txt       # 프린터 없이 신호 시험(공개 자료의 실제 프레임과 바이트 비교)
node mobile-selftest.js                 # 모바일판 신호 시험
```

## 고마운 곳

신호 정리는 [lanyangyin/memobird-pocket-printer](https://github.com/lanyangyin/memobird-pocket-printer) (MIT) 의 분석을 따랐습니다. 코드는 휴롬에서 새로 썼습니다.

---

**English** — HuPrint prints to the Youdao (有道) mini thermal printer (Memobird family, BLE) without the Chinese app or login. Mobile: open the GitHub Pages URL in Android Chrome (Web Bluetooth). PC: single exe for Windows 10/11 using built-in WinRT Bluetooth. No network traffic. Protocol notes credit lanyangyin/memobird-pocket-printer (MIT).
