// 플레이 로그 수집용 Google Apps Script (웹 앱).
// 게임이 판 하나의 JSONL 전체를 POST하면 Drive 폴더에 <sessionId>.jsonl로 저장한다(같은 판은 덮어쓰기 — 재전송해도 중복 없음).
// 설정 방법은 같은 폴더의 README.md 참고.

const FOLDER_ID = 'PUT_DRIVE_FOLDER_ID';
const TOKEN = 'PUT_SHARED_TOKEN';

function doGet(e) {
  return ContentService.createTextOutput('alive');
}

function doPost(e) {
  let data;
  try {
    data = JSON.parse(e.postData.contents);
  } catch (err) {
    return ContentService.createTextOutput('bad');
  }

  if (!data || data.token !== TOKEN) return ContentService.createTextOutput('bad');
  if (typeof data.sessionId !== 'string' || !/^[A-Za-z0-9_-]{1,80}$/.test(data.sessionId)) {
    return ContentService.createTextOutput('bad');
  }
  if (typeof data.body !== 'string') return ContentService.createTextOutput('bad');

  const lock = LockService.getScriptLock();
  lock.waitLock(20000);
  try {
    const folder = DriveApp.getFolderById(FOLDER_ID);
    const name = data.sessionId + '.jsonl';
    const files = folder.getFilesByName(name);
    if (files.hasNext()) {
      files.next().setContent(data.body);
    } else {
      folder.createFile(name, data.body, MimeType.PLAIN_TEXT);
    }
  } finally {
    lock.releaseLock();
  }
  return ContentService.createTextOutput('ok');
}
