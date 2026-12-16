// Java 21 + Spring MVC and spring-test 7.0.2. No server or network needed.
import org.springframework.core.annotation.Order;
import org.springframework.http.ResponseEntity;
import org.springframework.http.HttpHeaders;
import org.springframework.http.HttpStatusCode;
import org.springframework.web.context.request.WebRequest;
import org.springframework.test.web.servlet.setup.MockMvcBuilders;
import org.springframework.web.bind.MissingServletRequestParameterException;
import org.springframework.web.bind.annotation.ExceptionHandler;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;
import org.springframework.web.bind.annotation.RestControllerAdvice;
import org.springframework.web.servlet.mvc.method.annotation.ResponseEntityExceptionHandler;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;

public class AdviceOrder {
    @RestController
    static class Reports {
        @GetMapping("/report")
        String page(@RequestParam("page") int page) {
            if (page == 0) throw new Duplicate();
            return "OK";
        }
    }

    static class Duplicate extends RuntimeException {}

    @RestControllerAdvice
    @Order(20)
    static class ApiErrors {
        @ExceptionHandler(MissingServletRequestParameterException.class)
        ResponseEntity<Void> missing() {
            return ResponseEntity.badRequest().header("X-Rule", "required").build();
        }
    }

    @RestControllerAdvice
    @Order(10)
    static class TooWide extends ResponseEntityExceptionHandler {
        // Instrument the inherited path. No JSON converter is needed in this test.
        @Override
        protected ResponseEntity<Object> createResponseEntity(
                Object body, HttpHeaders headers, HttpStatusCode status, WebRequest request) {
            return ResponseEntity.status(status).headers(headers)
                .header("X-Rule", "inherited").build();
        }

        @ExceptionHandler(Duplicate.class)
        ResponseEntity<Void> duplicate() {
            return ResponseEntity.status(409).header("X-Rule", "duplicate").build();
        }
    }

    @RestControllerAdvice
    @Order(10)
    static class Narrow {
        @ExceptionHandler(Duplicate.class)
        ResponseEntity<Void> duplicate() {
            return ResponseEntity.status(409).header("X-Rule", "duplicate").build();
        }
    }

    public static void main(String[] args) throws Exception {
        for (Object policy : new Object[] { new TooWide(), new Narrow() }) {
            var mvc = MockMvcBuilders.standaloneSetup(new Reports())
                .setControllerAdvice(new ApiErrors(), policy).build();
            var missing = mvc.perform(get("/report")).andReturn().getResponse();
            var conflict = mvc.perform(get("/report").param("page", "0"))
                .andReturn().getResponse();
            String expected = policy instanceof Narrow ? "required" : "inherited";
            System.out.printf("%s: missing=%d rule=%s; duplicate=%d rule=%s%n",
                policy.getClass().getSimpleName(), missing.getStatus(),
                missing.getHeader("X-Rule"), conflict.getStatus(), conflict.getHeader("X-Rule"));
            if (missing.getStatus() != 400 || !expected.equals(missing.getHeader("X-Rule")) ||
                conflict.getStatus() != 409 || !"duplicate".equals(conflict.getHeader("X-Rule"))) {
                throw new AssertionError("Unexpected resolver");
            }
        }
    }
}
