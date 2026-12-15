import { defineConfig } from 'orval'

/**
 * Generates Angular HttpClient services from the API OpenAPI document.
 *
 * Refresh:
 *   npm run api:generate
 * (exports openapi.json from the API test host, then runs Orval)
 */
export default defineConfig({
  imsso: {
    input: {
      target: './openapi/openapi.json',
    },
    output: {
      mode: 'tags-split',
      target: 'src/app/api/generated',
      schemas: 'src/app/api/generated/models',
      client: 'angular',
      clean: true,
      prettier: true,
      override: {
        angular: {
          provideIn: 'root',
          retrievalClient: 'httpClient',
        },
        mutator: {
          path: 'src/app/api/api-http.ts',
          name: 'apiHttp',
        },
      },
    },
  },
})
