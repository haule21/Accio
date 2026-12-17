-- 테이블스페이스 사용량 확인 (예시)
SELECT
    tablespace_name,
    ROUND(used_space * 8 / 1024, 2) AS used_mb,
    ROUND(tablespace_size * 8 / 1024, 2) AS total_mb
FROM dba_tablespace_usage_metrics;
