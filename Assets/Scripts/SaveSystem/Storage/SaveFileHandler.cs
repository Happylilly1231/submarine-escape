using System;
using System.IO;
using UnityEngine;

/// <summary>
/// 세이브 파일 입출력 및 암호화 관리
/// </summary>
public static class SaveFileHandler
{
    private const string FileName = "SavePointDataCollection.dat";

    public static string SaveFilePath =>
        Path.Combine(SavePathHelper.GetSaveFolderPath(), FileName);

    /// <summary>
    /// 플랫폼 유저 정보 확인
    /// </summary>
    private static bool CanAccessFile()
    {
#if PLATFORM_STEAM || PLATFORM_STOVE
        if (!SavePathHelper.HasValidPlatformUserId())
        {
            Debug.LogWarning("[SaveFileHandler] 플랫폼 유저 ID 수신 대기 중");

            return false;
        }
#endif

        return true;
    }

    /// <summary>
    /// 세이브 파일 존재 여부
    /// </summary>
    public static bool Exists()
    {
        return CanAccessFile() && File.Exists(SaveFilePath);
    }

    /// <summary>
    /// 전체 세이브 데이터 파일 저장
    /// </summary>
    public static bool Save(SavePointDataCollection data)
    {
        if (data == null || !CanAccessFile())
            return false;

        if (data.saveVersion != SavePointDataCollection.CurrentVersion)
        {
            Debug.LogError("[SaveFileHandler] 저장 데이터 버전 불일치");
            return false;
        }

        try
        {
            string path = SaveFilePath;
            string directory = Path.GetDirectoryName(path);

            Directory.CreateDirectory(directory);

            // JSON 직렬화
            string json = JsonUtility.ToJson(data);

            // AES 암호화
            string encryptedData = SaveEncryption.Encrypt(json);

            // HMAC 생성
            string hmac = SaveEncryption.CreateHMAC(encryptedData);

            EncryptedSaveData encryptedSaveData = new EncryptedSaveData
            {
                encryptedData = encryptedData,
                hmac = hmac
            };

            string encryptedJson =
                JsonUtility.ToJson(encryptedSaveData, true);

            // SavePointDataCollection.data.tmp 임시 파일 작성
            // .dat 새로운 저장 파일
            // .dat.bak 이전 저장 파일

            // 임시 파일에 먼저 저장
            string tempPath = path + ".tmp";

            File.WriteAllText(tempPath, encryptedJson);

            // 기존 파일이 존재하면 교체 및 백업
            if (File.Exists(path))
            {
                File.Replace(tempPath, path, path + ".bak");
            }
            else
            {
                File.Move(tempPath, path);
            }

            Debug.Log($"[SaveFileHandler] 저장 완료: {path}");

            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[SaveFileHandler] 저장 실패: {e.Message}");

            return false;
        }
    }

    /// <summary>
    /// 전체 세이브 데이터 불러오기
    /// </summary>
    public static SavePointDataCollection Load()
    {
        if (!CanAccessFile())
        {
            throw new InvalidOperationException("플랫폼 유저 정보가 초기화되지 않았습니다.");
        }

        string path = SaveFilePath;

        if (!File.Exists(path))
            return null;

        try
        {
            string encryptedJson = File.ReadAllText(path);

            EncryptedSaveData encryptedData =
                JsonUtility.FromJson<EncryptedSaveData>(encryptedJson);

            // 암호화 데이터 유효성 검사
            if (encryptedData == null ||
                string.IsNullOrEmpty(encryptedData.encryptedData) ||
                string.IsNullOrEmpty(encryptedData.hmac))
            {
                throw new InvalidDataException("세이브 데이터가 손상되었습니다.");
            }

            // HMAC 검증
            bool isValid = SaveEncryption.VerifyHMAC(
                encryptedData.encryptedData,
                encryptedData.hmac
            );

            if (!isValid)
            {
                throw new InvalidDataException("세이브 데이터가 손상되었거나 변조되었습니다.");
            }

            // 복호화
            string json = SaveEncryption.Decrypt(encryptedData.encryptedData);

            // JSON 역직렬화
            SavePointDataCollection data =
                JsonUtility.FromJson<SavePointDataCollection>(json);

            if (data == null || data.savePointList == null)
            {
                throw new InvalidDataException(
                    "세이브 데이터 변환에 실패했습니다."
                );
            }

            // 데이터 버전 검사
            if (data.saveVersion != SavePointDataCollection.CurrentVersion)
            {
                throw new NotSupportedException($"지원하지 않는 세이브 버전: {data.saveVersion}");
            }

            Debug.Log("[SaveFileHandler] 불러오기 완료");

            return data;
        }
        catch (InvalidDataException e)
        {
            Debug.LogError($"[SaveFileHandler] 불러오기 실패: {e.Message}");

            BackupCorruptedSave(path);

            throw;
        }
    }

    /// <summary>
    /// 손상된 세이브 파일 백업
    /// </summary>
    private static void BackupCorruptedSave(string path)
    {
        try
        {
            if (!File.Exists(path))
                return;

            string date = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");

            string backupPath = path + $".corrupted_{date}";

            File.Copy(path, backupPath);

            Debug.LogWarning($"[SaveFileHandler] 손상 파일 백업: {backupPath}");
        }
        catch (Exception e)
        {
            Debug.LogError($"[SaveFileHandler] 백업 실패: {e.Message}");
        }
    }

    /// <summary>
    /// 세이브 파일 및 백업 삭제
    /// </summary>
    public static bool Delete()
    {
        if (!CanAccessFile())
            return false;

        try
        {
            string path = SaveFilePath;

            if (File.Exists(path))
                File.Delete(path);

            if (File.Exists(path + ".bak"))
                File.Delete(path + ".bak");

            if (File.Exists(path + ".tmp"))
                File.Delete(path + ".tmp");

            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[SaveFileHandler] 삭제 실패: {e.Message}");

            return false;
        }
    }
}