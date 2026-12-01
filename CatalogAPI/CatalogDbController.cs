using CatalogAPI.Data;
using CatalogAPI.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CatalogAPI.Controllers;

[ApiController]
[Route("api/CatalogDb")]
public class CatalogDbController : ControllerBase
{
    private readonly CatalogDbContext _context;

    public CatalogDbController(CatalogDbContext context)
    {
        _context = context;
    }

    [HttpGet("get-all")]
    public async Task<ActionResult<List<Product>>> GetAll()
    {
        return Ok(await _context.Products.ToListAsync());
    }

    [HttpGet("get-by-id/{id}")]
    public async Task<ActionResult<Product>> GetById(int id)
    {
        var product = await _context.Products.FindAsync(id);
        if (product == null) return NotFound();
        return Ok(product);
    }

    [HttpPost("create")]
    public async Task<ActionResult<Product>> CreateProduct(Product product)
    {
        try
        {
            _context.Products.Add(product);
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            return BadRequest(ex.InnerException?.Message ?? ex.Message);
        }

        return CreatedAtAction(nameof(GetById), new { id = product.Id }, product);
    }

    [HttpPut("edit/{id}")]
    public async Task<IActionResult> Edit(int id, Product product)
    {
        if (id != product.Id) return BadRequest();

        if (!await _context.Products.AnyAsync(p => p.Id == id)) return NotFound();

        _context.Entry(product).State = EntityState.Modified;
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            return BadRequest(ex.InnerException?.Message ?? ex.Message);
        }

        return NoContent();
    }

    [HttpDelete("delete/{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var product = await _context.Products.FindAsync(id);
        if (product == null) return NotFound();

        _context.Products.Remove(product);
        await _context.SaveChangesAsync();
        return NoContent();
    }

    // op = "sup" (>=) ou "inf" (<=)
    [HttpGet("filter-by-price")]
    public async Task<ActionResult<List<Product>>> FilterByPrice(decimal price, string op)
    {
        IQueryable<Product> query = _context.Products;

        if (op == "sup") query = query.Where(p => p.Price >= price);
        else if (op == "inf") query = query.Where(p => p.Price <= price);
        else return BadRequest("op doit valoir 'sup' ou 'inf'.");

        return Ok(await query.ToListAsync());
    }
}
