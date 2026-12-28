using System;

/// <summary>
/// 암호화된 세이브 파일 데이터
/// </summary>
[Serializable]
public class EncryptedSaveData
{
    public string encryptedData;
    public string hmac;
}