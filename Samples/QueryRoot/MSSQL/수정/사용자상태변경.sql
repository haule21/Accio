-- 사용자 활성/비활성 토글 (예시 - 실제 운영 전 WHERE 절 꼭 확인!)
UPDATE dbo.Users
SET IsActive = @IsActive
WHERE Id = @UserId;
