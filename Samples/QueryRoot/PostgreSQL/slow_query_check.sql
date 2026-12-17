-- 느린 쿼리 확인 (pg_stat_statements 확장 필요, 예시)
SELECT query, calls, total_exec_time, mean_exec_time
FROM pg_stat_statements
ORDER BY mean_exec_time DESC
LIMIT 20;
