-- 활성 사용자 목록 조회 (예시)
SELECT TOP 100
    u.Id,
    u.Name,
    u.Email,
    u.CreatedAt
FROM dbo.Users u
WHERE u.IsActive = 1
ORDER BY u.CreatedAt DESC;
