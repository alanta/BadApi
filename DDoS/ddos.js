import http from 'k6/http';
import { check } from 'k6';

// Load test for the DDoS lab. Run it from the root of the repository:
//
//   k6 run -e ENDPOINT=bad DDoS/ddos.js
//
// ENDPOINT: bad, better or good
// DURATION: how long to send requests, defaults to 5m
// BASE_URL: defaults to http://localhost:5062

const endpoint = __ENV.ENDPOINT || 'bad';
const baseUrl = __ENV.BASE_URL || 'http://localhost:5062';

if (!['bad', 'better', 'good'].includes(endpoint)) {
  throw new Error('ENDPOINT must be bad, better or good');
}

export const options = {
  scenarios: {
    ddos: {
      // Start 20 requests per second, no matter how slow the API responds
      executor: 'constant-arrival-rate',
      rate: 20,
      timeUnit: '1s',
      duration: __ENV.DURATION || '5m',
      preAllocatedVUs: 500,
      maxVUs: 1500,
    },
  },
};

export default function () {
  const response = http.post(`${baseUrl}/ddos/${endpoint}?id=1`);
  check(response, { 'status is 200': (r) => r.status === 200 });
}
