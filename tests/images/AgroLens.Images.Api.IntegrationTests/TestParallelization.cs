using Xunit;

// Each test class fixture starts its own PostgreSQL and RabbitMQ containers. Running
// classes in parallel creates up to ten containers at once, and the Docker API call in
// DockerContainer.StartAsync timed out under that load.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
