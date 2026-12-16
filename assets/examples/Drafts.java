// Java 21, pgJDBC 42.7.8. Use a disposable PostgreSQL database.
// Each invocation creates a plain table with a random name, then drops it.
import java.sql.Connection;
import java.sql.DriverManager;
import java.sql.SQLException;
import java.util.UUID;
import java.util.concurrent.TimeUnit;

public class Drafts {
    private static final String TABLE = "demo_" + UUID.randomUUID().toString().replace("-", "");

    static Connection connect() throws SQLException {
        return DriverManager.getConnection(System.getenv("DEMO_JDBC"),
            System.getenv("DEMO_USER"), System.getenv("DEMO_PASSWORD"));
    }

    static int execute(Connection connection, String sql) throws SQLException {
        try (var s = connection.createStatement()) {
            s.setQueryTimeout(10);
            return s.executeUpdate(sql.replace("@draft", TABLE));
        }
    }

    // Wait for PostgreSQL to confirm the competing statement is blocked.
    static void awaitBlock(Connection blocker) throws Exception {
        long deadline = System.nanoTime() + TimeUnit.SECONDS.toNanos(5);
        try (var q = blocker.createStatement()) {
            while (System.nanoTime() < deadline) {
                try (var rows = q.executeQuery("""
                    SELECT EXISTS (
                      SELECT FROM pg_stat_activity
                      WHERE pg_backend_pid() = ANY(pg_blocking_pids(pid))
                    )
                    """)) {
                    rows.next();
                    if (rows.getBoolean(1)) return;
                }
                Thread.sleep(10);
            }
            throw new AssertionError("No waiting writer observed");
        }
    }

    static void race(Connection a, Connection b, boolean commit) throws Exception {
        String insert = "INSERT INTO @draft VALUES (11, 5, 90, 'draft')";
        a.setAutoCommit(false);
        try (var pool = java.util.concurrent.Executors.newSingleThreadExecutor()) {
            try {
                execute(a, insert);
                var other = pool.submit(() -> {
                    try {
                        execute(b, insert);
                        return "inserted";
                    } catch (SQLException ex) {
                        if (!"23505".equals(ex.getSQLState())) throw ex;
                        return ex.getSQLState();
                    }
                });
                awaitBlock(a);
                if (commit) a.commit(); else a.rollback();
                String outcome = other.get(12, TimeUnit.SECONDS);
                System.out.println((commit ? "COMMIT" : "ROLLBACK") + " -> B: " + outcome);
                if (!outcome.equals(commit ? "23505" : "inserted")) throw new AssertionError();
            } finally {
                a.rollback();
                a.setAutoCommit(true);
            }
        }
        if (execute(a, "UPDATE @draft SET state='closed' WHERE state='draft'") != 1)
            throw new AssertionError("Expected one open draft");
    }

    public static void main(String[] args) throws Exception {
        try (var a = connect(); var b = connect()) {
            execute(a, """
                CREATE TABLE @draft (
                  owner_id int NOT NULL, kind int NOT NULL, invite_id int,
                  state text NOT NULL CHECK (state IN ('draft','review','closed'))
                )
                """);
            try {
                execute(a, """
                    CREATE UNIQUE INDEX ON @draft(invite_id)
                    WHERE invite_id IS NOT NULL AND state IN ('draft','review')
                    """);
                execute(a, """
                    CREATE UNIQUE INDEX ON @draft(owner_id,kind)
                    WHERE invite_id IS NULL AND state IN ('draft','review')
                    """);
                race(a, b, true);
                race(a, b, false);
                execute(a, "INSERT INTO @draft VALUES (11,5,NULL,'draft'),(11,5,90,'review'),(11,5,91,'draft')");
                try {
                    execute(a, "INSERT INTO @draft VALUES (11,5,NULL,'review')");
                    throw new AssertionError("Expected a second direct draft to fail");
                } catch (SQLException e) {
                    if (!"23505".equals(e.getSQLState())) throw e;
                }
                System.out.println("Independent invitations accepted. Second direct draft refused.");
            } finally {
                execute(a, "DROP TABLE @draft");
            }
        }
    }
}
